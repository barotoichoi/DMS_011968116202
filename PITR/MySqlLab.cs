using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Mỗi đối tượng quản lý đúng một tiến trình mysqld riêng của lần chạy này.
sealed class MySqlLab(string bin, string root, string label, int id) : IDisposable
{
    public string Data { get; } = Path.Combine(root, "temp", label);
    public int Port { get; private set; }
    public string Version { get; private set; } = "";
    readonly string admin = Path.Combine(root, "temp", label + ".cnf");
    readonly string importer = Path.Combine(root, "temp", label + "-import.cnf");
    readonly string init = Path.Combine(root, "temp", label + "-init.sql");
    readonly string log = Path.Combine(root, label + ".log");
    Process? server;
    bool ready;

    ProcessStartInfo Command(string tool, params string[] args)
    {
        var info = new ProcessStartInfo(Path.Combine(bin, tool + ".exe")) {
            WorkingDirectory = Directory.GetParent(Data)!.FullName,
            UseShellExecute = false, CreateNoWindow = true
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        info.Environment.Remove("MYSQL_PWD");
        info.Environment["MYSQL_TEST_LOGIN_FILE"] = Path.Combine(Data, "no-login-path");
        return info;
    }

    // Truyền dữ liệu qua stream nhị phân để không làm hỏng dump hoặc binlog trên Windows.
    static async Task<string> Execute(ProcessStartInfo info, string? input = null, string? output = null)
    {
        info.RedirectStandardInput = info.RedirectStandardOutput = info.RedirectStandardError = true;
        info.StandardOutputEncoding = Encoding.UTF8;
        using var process = Process.Start(info) ?? throw new IOException("Không chạy được công cụ MySQL.");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        using var stop = timeout.Token.Register(() => {
            try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { }
        });
        var errors = process.StandardError.ReadToEndAsync();
        using var dest = output == null ? null : File.Create(output);
        var text = dest == null ? process.StandardOutput.ReadToEndAsync() : Task.FromResult("");
        Task stdout = dest == null ? text : process.StandardOutput.BaseStream.CopyToAsync(dest);
        try {
            using var stdin = process.StandardInput;
            if (input != null) {
                using var src = File.OpenRead(input);
                await src.CopyToAsync(stdin.BaseStream);
            }
        } catch (IOException) {
            if (!process.WaitForExit(3000) || process.ExitCode == 0) throw;
        }
        await process.WaitForExitAsync();
        await stdout;
        string err = (await errors).Trim();
        if (timeout.IsCancellationRequested) throw new TimeoutException("MySQL quá 10 phút.");
        if (process.ExitCode != 0)
            throw new Exception($"{Path.GetFileName(info.FileName)} ({process.ExitCode}): {err}");
        return (await text).TrimEnd('\r','\n');
    }

    static string Run(ProcessStartInfo cmd, string? input = null, string? output = null) =>
        Execute(cmd, input, output).GetAwaiter().GetResult();

    static string Password() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    string[] Connection(string file) => [$"--defaults-file={file}", "--protocol=TCP",
        "--host=127.0.0.1", $"--port={Port}",
        "--default-character-set=utf8mb4"];

    ProcessStartInfo Client(string file, params string[] args) => Command("mysql",
        [..Connection(file), "--connect-timeout=4", "--binary-mode", "--local-infile=0", "--batch", "--skip-column-names",
         "--skip-reconnect", ..args]);

    public void Start()
    {
        Directory.CreateDirectory(Data);
        string home = Directory.GetParent(bin)!.FullName;
        string[] common = ["--no-defaults", $"--basedir={home}", $"--datadir={Data}",
                           $"--log-error={log}", "--secure-file-priv=NULL", "--innodb-buffer-pool-size=64M"];
        // Không mở cổng lúc khởi tạo. Đặt mật khẩu một lần qua init-file trước khi nhận kết nối.
        Run(Command("mysqld", [..common, "--initialize-insecure"]));
        string pwd = Password(), importPwd = Password();
        File.WriteAllText(admin, $"[client]\nuser=root\npassword={pwd}\n");
        File.WriteAllText(importer, $"[client]\nuser=tv4_import\npassword={importPwd}\n");
        File.WriteAllText(init, $"ALTER USER 'root'@'localhost' IDENTIFIED BY '{pwd}';\n" +
            "CREATE DATABASE uni CHARACTER SET utf8mb4;\n" +
            $"CREATE USER 'tv4_import'@'localhost' IDENTIFIED BY '{importPwd}';\n" +
            "GRANT ALL PRIVILEGES ON uni.* TO 'tv4_import'@'localhost';\n");
        using (var listener = new TcpListener(IPAddress.Loopback, 0)) {
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        server = Process.Start(Command("mysqld", [..common, $"--init-file={init}",
            "--bind-address=127.0.0.1", $"--port={Port}", "--mysqlx=OFF", $"--server-id={id}",
            "--log-bin=binlog", "--binlog-format=ROW", "--sync-binlog=1", "--event-scheduler=OFF",
            "--local-infile=OFF", $"--pid-file={Path.Combine(Data,"server.pid")}"]))
            ?? throw new IOException("Không khởi động được MySQL.");
        var timer = Stopwatch.StartNew();
        string last = "";
        while (!server.HasExited && timer.Elapsed.TotalSeconds < 90) {
            Thread.Sleep(350);
            string reply;
            try {
                reply = Run(Client(admin, "--raw", "-e",
                    "SELECT @@datadir,@@port,@@server_id,@@log_bin,@@binlog_format,VERSION()"));
            } catch (Exception e) { last = e.Message; continue; }
            string[] result = reply.Split('\t');
            if (result.Length != 6 || !Path.TrimEndingDirectorySeparator(Path.GetFullPath(result[0]))
                    .Equals(Data, StringComparison.OrdinalIgnoreCase) ||
                result[1] != Port.ToString() || result[2] != id.ToString() ||
                result[3] != "1" || result[4] != "ROW")
                throw new Exception("Không đúng máy chủ thử nghiệm hoặc binlog chưa bật.");
            Version = result[5];
            ready = true;
            File.Delete(init);
            return;
        }
        throw new Exception($"Không khởi động được MySQL. Xem {log}. {last}");
    }

    public string Sql(string sql) => Run(Client(admin, "uni", "-e", sql));
    // Giữ cùng kết nối trong các bước UPDATE và ROLLBACK của UniDesk.
    public ProcessStartInfo Session() => Client(admin, "--unbuffered", "uni");
    public string Now() => Sql("SELECT DATE_FORMAT(UTC_TIMESTAMP(6),'%Y-%m-%d %H:%i:%s.%f+00')");
    public void Import(string file) => Run(Client(importer, "uni"), input: file);
    public void Restore(string file) => Run(Client(admin, "uni"), input: file);

    public void Dump(string file) => Run(Command("mysqldump", [..Connection(admin),
        "--single-transaction", "--quick", "--hex-blob", "--no-tablespaces",
        "--set-gtid-purged=OFF", "--skip-add-locks", "uni"]), output: file);

    public BinPoint Position()
    {
        var command = Version.StartsWith("8.0.") ? "SHOW MASTER STATUS" : "SHOW BINARY LOG STATUS";
        var parts = Sql(command).Split('\t');
        if (parts.Length < 2 || !Regex.IsMatch(parts[0], @"^binlog\.\d+$"))
            throw new Exception("Không xác định được tọa độ binary log.");
        return new BinPoint(parts[0], long.Parse(parts[1]));
    }

    public void Extract(BinPoint start, BinPoint end, string file, bool decode)
    {
        if (start.File != end.File || end.Offset <= start.Offset)
            throw new Exception("Cửa sổ demo phải nằm trong cùng một file binlog, đúng thứ tự.");
        string[] mode = decode ? ["--base64-output=DECODE-ROWS", "-vv"] : [];
        Run(Command("mysqlbinlog", ["--no-defaults", "--verify-binlog-checksum",
            $"--start-position={start.Offset}", $"--stop-position={end.Offset}",
            ..mode, Path.Combine(Data,start.File)]), output: file);
    }

    public string OpenViewer()
    {
        string password = Password();
        string file = Path.Combine(Data, "viewer.sql");
        try {
            File.WriteAllText(file, $"CREATE USER 'tv4_view'@'localhost' IDENTIFIED BY '{password}';\n" +
                "GRANT SELECT, SHOW VIEW ON uni.* TO 'tv4_view'@'localhost';\n");
            Restore(file);
            return password;
        } finally { File.Delete(file); }
    }

    public void Dispose()
    {
        try {
            if (server != null && !server.HasExited) {
                if (ready) {
                    try { Sql("SHUTDOWN"); }
                    catch (Exception e) { Console.Error.WriteLine(e.Message); }
                }
                if (!server.WaitForExit(ready ? 30000 : 1500)) {
                    // Chỉ dừng tiến trình con do đối tượng này khởi động.
                    server.Kill();
                    server.WaitForExit();
                }
            }
        } finally {
            server?.Dispose();
            foreach (string path in new[] {admin, importer, init}) File.Delete(path);
        }
    }
}

record BinPoint(string File, long Offset)
{
    public override string ToString() => $"{File}:{Offset}";
}
