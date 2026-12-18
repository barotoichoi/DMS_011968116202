using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Npgsql;

// Không kết nối với dịch vụ PostgreSQL của máy. Tất cả đường dẫn do app tự tạo.
sealed class PgLab
{
    public const string User = "tv4_lab";
    public const string Db = "uni_tv4";
    public const string Owner = "tv4_import";
    public readonly string OwnerPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    public readonly string Password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    public readonly string Bin;
    public readonly string Root, Scratch, Source, Backup, Archive, Target;
    public readonly int Port;
    public int RestorePort { get; private set; }
    private readonly List<string> started = new();

    public PgLab(string? preferred)
    {
        string pg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PostgreSQL");
        string[] dirs = preferred != null ? [preferred] :
            [Path.Combine(pg, "19", "bin"), @"D:\SQL\bin"];
        Bin = dirs.FirstOrDefault(dir => new[] {"pg_ctl","initdb","postgres","pg_basebackup","pg_verifybackup","pg_waldump","pg_restore"}
            .All(tool => File.Exists(Path.Combine(dir, tool + ".exe"))))
            ?? throw new Exception(@"Thiếu bộ công cụ PostgreSQL 19. Dùng --bin ""C:\Program Files\PostgreSQL\19\bin"".");
        Port = FreePort();
        Root = Path.GetFullPath(Path.Combine("KetQua", DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N")[..8]));
        Scratch = Path.Combine(Root,"temp");
        Source = Path.Combine(Scratch,"source");
        Target = Path.Combine(Scratch,"restored");
        Backup = Path.Combine(Scratch,"base");
        Archive = Path.Combine(Scratch,"wal");
        if (Directory.Exists(Root)) throw new Exception("Thư mục đã tồn tại.");
        Directory.CreateDirectory(Archive);
    }

    static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public string Tool(string name, params string[] args)
    {
        // Trên Windows, postgres có thể giữ pipe của pg_ctl sau khi pg_ctl thoát.
        // Khi start, dùng log -l thay vì chờ EOF của pipe.
        bool capture = name != "pg_ctl" || !args.Contains("start");
        var info = new ProcessStartInfo(Path.Combine(Bin, name + ".exe")) {
            WorkingDirectory = Scratch, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardError = capture, RedirectStandardOutput = capture
        };
        foreach (var key in info.Environment.Keys.Where(k => k.StartsWith("PG", StringComparison.OrdinalIgnoreCase)).ToArray())
            info.Environment.Remove(key);
        info.Environment["PATH"] = Bin + ";" + info.Environment["PATH"];
        info.Environment["LC_ALL"] = "C";
        if (name == "pg_basebackup") info.Environment["PGPASSWORD"] = Password;
        if (name == "pg_restore") info.Environment["PGPASSWORD"] = OwnerPassword;
        foreach (string arg in args) info.ArgumentList.Add(arg);
        using var p = Process.Start(info) ?? throw new Exception("Không mở được " + name);
        var stdout = capture ? p.StandardOutput.ReadToEndAsync() : Task.FromResult("");
        var stderr = capture ? p.StandardError.ReadToEndAsync() : Task.FromResult("Xem log của cụm thử nghiệm.");
        if (!p.WaitForExit(600000)) {
            p.Kill(entireProcessTree: true);
            throw new TimeoutException(name + " quá 10 phút");
        }
        var output = (stdout.Result + stderr.Result).Trim();
        if (p.ExitCode != 0) throw new Exception($"{name} ({p.ExitCode}): {output}");
        return output;
    }

    public void Init()
    {
        var pw = Path.Combine(Scratch,"init.pw");
        File.WriteAllText(pw, Password + "\n", Encoding.ASCII);
        try {
            Tool("initdb", "-D", Source, "-U", User, "--pwfile", pw, "--auth=scram-sha-256",
                 "--locale=C", "--encoding=UTF8", "--wal-segsize=16");
        } finally { File.Delete(pw); }

        // Đường dẫn trong archive_command tương đối với thư mục dữ liệu nguồn.
        File.AppendAllText(Path.Combine(Source,"postgresql.conf"), $"""

            listen_addresses = '127.0.0.1'
            port = {Port}
            timezone = 'UTC'
            log_timezone = 'UTC'
            wal_level = replica
            max_wal_senders = 4
            archive_mode = on
            archive_command = 'copy /B /Y "%p" "..\\wal\\%f" >NUL'
            shared_buffers = '64MB'
            max_connections = 20
            """.ReplaceLineEndings("\n") + "\n");
        Start(Source);
    }

    void Start(string data)
    {
        var log = Path.Combine(Root, Path.GetFileName(data) + ".log");
        started.Add(data);
        Tool("pg_ctl", "-D", data, "-l", log, "-w", "-s", "-t", "60", "start");
    }

    public NpgsqlConnection Open(bool restored = false, string db = Db, bool owner = false)
    {
        string dir = restored ? Target : Source;
        var builder = new NpgsqlConnectionStringBuilder {
            Host = "127.0.0.1", Port = restored ? RestorePort : Port,
            Username = owner ? Owner : User, Password = owner ? OwnerPassword : Password, Database = db, Pooling = false,
            SslMode = SslMode.Disable, Timeout = 10, CommandTimeout = 150
        };
        var c = new NpgsqlConnection(builder.ConnectionString);
        try {
            c.Open();
            using var cmd = new NpgsqlCommand("SHOW data_directory", c);
            if (!Path.GetFullPath((string)cmd.ExecuteScalar()!).Equals(dir, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Sai thư mục dữ liệu, dừng để bảo vệ CSDL khác.");
            return c;
        } catch { c.Dispose(); throw; }
    }

    public void Import(string archive)
    {
        // Nạp archive bằng vai trò không phải superuser trong một database trống, riêng biệt.
        using (var admin = Open(db:"postgres")) {
            using var role = new NpgsqlCommand($"CREATE ROLE {Owner} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '{OwnerPassword}'",admin);
            role.ExecuteNonQuery();
            using var checkDir = new NpgsqlCommand($"GRANT pg_read_all_settings TO {Owner}",admin);
            checkDir.ExecuteNonQuery();
            using var create = new NpgsqlCommand($"CREATE DATABASE {Db} OWNER {Owner} TEMPLATE template0",admin);
            create.ExecuteNonQuery();
        }
        Tool("pg_restore","-h","127.0.0.1","-p",Port.ToString(),"-U",Owner,"-w",
            "-Fc","--no-owner","--no-privileges","--no-tablespaces","--no-subscriptions",
            "--no-publications","--exit-on-error","--single-transaction","-d",Db,archive);
    }

    public void BaseBackup()
    {
        Tool("pg_basebackup", "-h","127.0.0.1", "-p",Port.ToString(), "-U",User, "-w",
            "-D",Backup, "-F","plain", "-X","stream", "-c","fast");
        Tool("pg_verifybackup", Backup);
    }

    public void Recover(string time)
    {
        // Giữ nguyên bản sao lưu đã kiểm tra. Chỉ khởi động bản sao thứ hai.
        foreach (var dir in Directory.EnumerateDirectories(Backup, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(Target,Path.GetRelativePath(Backup, dir)));
        foreach (var file in Directory.EnumerateFiles(Backup, "*", SearchOption.AllDirectories))
            File.Copy(file,Path.Combine(Target,Path.GetRelativePath(Backup, file)));
        RestorePort = FreePort();
        var settings = $"""
            port = {RestorePort}
            archive_mode = off
            archive_command = ''
            restore_command = 'copy /B /Y "..\\wal\\%f" "%p" >NUL'
            recovery_target_time = '{time}'
            recovery_target_inclusive = true
            recovery_target_action = 'promote'
            """;
        File.WriteAllText(Path.Combine(Root, "recovery.conf.txt"), settings);
        File.AppendAllText(Path.Combine(Target,"postgresql.auto.conf"), "\n" + settings + "\n");
        File.WriteAllText(Path.Combine(Target,"recovery.signal"), "");
        Start(Target);
    }

    // pg_ctl có thể trả về ngay khi PostgreSQL mở được kết nối chỉ đọc.
    // Đợi quá trình phát lại WAL và chuyển sang chế độ ghi hoàn tất.
    public NpgsqlConnection OpenAfterRecovery()
    {
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < TimeSpan.FromSeconds(45)) {
            NpgsqlConnection? c = null;
            try {
                c = Open(restored:true);
                using var cmd = new NpgsqlCommand("SELECT pg_is_in_recovery()", c);
                if (cmd.ExecuteScalar() is false) return c;
            } catch (PostgresException ex) when (ex.SqlState == "57P03") {
                // Cụm đích còn khởi động.
            } catch { c?.Dispose(); throw; }
            c?.Dispose();
            Thread.Sleep(250);
        }
        throw new TimeoutException("Chưa hoàn tất phục hồi. Xem restored.log.");
    }

    public void Finish(bool keep)
    {
        bool stopped = true;
        foreach (var data in started.AsEnumerable().Reverse()) {
            try {
                if (File.Exists(Path.Combine(data,"postmaster.pid")))
                    Tool("pg_ctl", "-D",data, "-w","-t","45","stop","-m","fast");
                if (File.Exists(Path.Combine(data,"postmaster.pid"))) stopped = false;
            } catch (Exception ex) { Console.Error.WriteLine(ex.Message); stopped = false; }
        }
        if (!stopped) throw new Exception("Kiểm tra tiến trình trong thư mục temp trước khi dọn dẹp.");
        if (!keep && Directory.GetParent(Scratch)?.FullName == Root &&
            Path.GetFileName(Scratch) == "temp" && !File.GetAttributes(Scratch).HasFlag(FileAttributes.ReparsePoint))
            Directory.Delete(Scratch, recursive:true);
    }
}
