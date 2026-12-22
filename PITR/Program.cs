using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
string? work = null;
try {
    bool steps = args.Contains("--step"), demo = args.Contains("--demo"), keep = args.Contains("--keep");
    string? option(string name) {
        int i = Array.IndexOf(args, name);
        if (i < 0) return null;
        if (i+1 >= args.Length || args[i+1].StartsWith("--")) throw new Exception($"Thiếu giá trị {name}.");
        return args[i+1];
    }
    if (args.Contains("--help")) {
        Console.WriteLine("dotnet run -- [--step] [--demo | --file path.sql] [--bin path] [--keep]");
        return 0;
    }
    string? path = InputFile(demo, option("--file"));
    string bin = Path.TrimEndingDirectorySeparator(Path.GetFullPath(option("--bin") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"MySQL","MySQL Server 8.0","bin")));
    foreach (var name in new[] {"mysqld","mysql","mysqldump","mysqlbinlog"})
        if (!File.Exists(Path.Combine(bin,name+".exe"))) throw new Exception($"Thiếu {name}.exe trong {bin}. Dùng --bin để chọn MySQL Server 8.");
    string root = Path.GetFullPath(Path.Combine("KetQua", $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}"[..24]));
    if (Directory.Exists(root)) throw new Exception("Thư mục kết quả đã tồn tại.");
    work = Directory.CreateDirectory(Path.Combine(root,"temp")).FullName;
    Console.WriteLine($"Kết quả: {root}");
    using var log = new StreamWriter(Path.Combine(root,"minh-chung.txt"), false, new UTF8Encoding(true)) { AutoFlush = true };
    void Log(string line) { Console.WriteLine(line); log.WriteLine(line); }
    void Stage(int n, string title) {
        cancel.Token.ThrowIfCancellationRequested();
        if (steps && n > 1 && n != 6) {
            Console.Write("Nhấn Enter để tiếp tục...");
            if (Console.ReadLine() == null) throw new Exception("Thiếu đầu vào ở chế độ --step.");
        }
        cancel.Token.ThrowIfCancellationRequested();
        Log($"\n[{n}/7] {title}");
    }
    Snapshot Check(MySqlLab db, string title) {
        Snapshot s = Snapshot.Read(db);
        Log($"{title} | student_id=1 | {s.Email} | {s.Total:N0} dòng");
        Log($"departments={s.Departments}, courses={s.Courses}, students={s.Students}, enrollments={s.Enrollments}, grades={s.Grades}");
        Log($"pending={s.Pending}, invalid_references={s.Invalid}, students_sha256={s.Digest}");
        return s;
    }
    using var source = new MySqlLab(bin,root,"source",41);
    using var dest = new MySqlLab(bin,root,"restored",42);
    Stage(1, "Khởi tạo MySQL riêng và kiểm tra dữ liệu ban đầu");
    string file = path == null ? "Dữ liệu mẫu nhỏ (--demo)" : Path.GetFileName(path);
    string hash = "";
    string input = Path.Combine(work, "input.sql");
    if (path != null) {
        File.Copy(path,input);
        using var data = File.OpenRead(input);
        hash = Convert.ToHexString(SHA256.HashData(data));
    }
    Log($"Đầu vào: {file} {hash}");
    source.Start();
    Log($"MySQL {source.Version} | Nguồn 127.0.0.1:{source.Port}/uni | log_bin=ON, binlog_format=ROW");
    if (demo) {
        source.Import(SqlFile("00_Schema.sql"));
        source.Import(SqlFile("00_Demo.sql"));
    } else source.Import(input);
    if (source.Sql("SELECT COUNT(*) FROM information_schema.tables WHERE table_schema='uni' AND engine='InnoDB' AND table_name IN ('departments','courses','students','enrollments','grades')") != "5")
        throw new Exception("Cần đủ 5 bảng InnoDB của uni.");
    var a = Check(source,"A. Ban đầu");
    if (a.Invalid != 0 || a.Email is "tv4ok@example.com" or "tv4err@example.com")
        throw new Exception("Kiểm tra dữ liệu gốc, khóa ngoại và email sinh viên 1.");

    Stage(2, "Tạo Full Backup bằng mysqldump và ghi vị trí đầu binlog");
    string dump = Path.Combine(keep ? root : work,"base.sql");
    source.Sql("FLUSH BINARY LOGS");
    var start = source.Position();
    var timer = Stopwatch.StartNew();
    source.Dump(dump);
    timer.Stop();
    long bytes = new FileInfo(dump).Length;
    if (bytes == 0 || source.Position() != start) throw new Exception("Dump rỗng hoặc nguồn thay đổi trong lúc sao lưu.");
    Log($"mysqldump --single-transaction | {bytes:N0} byte | {timer.ElapsedMilliseconds} ms | {start}");

    Stage(3, "COMMIT giao dịch cập nhật đúng và ghi mốc gợi ý");
    Update(source,"02_GiaoDichDung.sql");
    var bEnd = source.Position();
    var b = Check(source,"B. Trước sự cố");
    Thread.Sleep(1100);
    string target = source.Now();
    Log("Mốc gợi ý (giờ Việt Nam): " + RecoveryTime.Display(target));

    Stage(4, "Mô phỏng ghi sai email rồi COMMIT trên nguồn thử nghiệm");
    Thread.Sleep(1100);
    Update(source,"03_SuCo.sql");
    var cEnd = source.Position();
    var c = Check(source,"C. Sau sự cố");

    Stage(5, "Đóng file binlog, đọc thời gian COMMIT và chọn điểm dừng");
    source.Sql("FLUSH BINARY LOGS");
    string decoded = Path.Combine(work,"decoded.txt");
    source.Extract(start,cEnd,decoded,decode:true);
    var tx = Binlog.ReadCommits(decoded);
    if (tx.Count != 2 || tx[0].End != bEnd.Offset || tx[1].End != cEnd.Offset ||
        string.CompareOrdinal(tx[0].Utc,target) >= 0 || string.CompareOrdinal(target,tx[1].Utc) >= 0)
        throw new Exception("Binlog không khớp hai giao dịch dự kiến. Dừng để tránh phát lại sai.");
    foreach (var t in tx) Log($"COMMIT {RecoveryTime.Display(t.Utc)} (UTC+7) | end_log_pos={t.End}");
    if (steps) target = RecoveryTime.Choose(tx[0].Utc,tx[1].Utc,target,cancel.Token);
    BinPoint stop = Binlog.StopAt(start,tx,target);
    if (stop != bEnd) throw new Exception("Mốc cần nằm giữa hai giao dịch B và C.");
    string range = $"--start-position={start.Offset} --stop-position={stop.Offset} {start.File}";
    Log($"Mốc phục hồi: {RecoveryTime.Display(target)} (UTC+7) | {target} UTC");
    Log($"mysqlbinlog {range}");
    File.WriteAllText(Path.Combine(root,"binlog.txt"),$"UTC: {target}\nB: {tx[0].Utc} {bEnd}\nC: {tx[1].Utc} {cEnd}\nmysqlbinlog {range}\n");
    if (keep) File.Copy(Path.Combine(source.Data,start.File),Path.Combine(root,start.File));

    Stage(6, "Nạp Full Backup vào MySQL đích rồi phát lại binlog đến mốc đã chọn");
    string replay = Path.Combine(keep ? root : work,"replay.sql");
    source.Extract(start,stop,replay,decode:false);
    dest.Start();
    Log($"Đích 127.0.0.1:{dest.Port}/uni");
    dest.Restore(dump);
    if (Snapshot.Read(dest) != a) throw new Exception("Bản sao lưu phục hồi chưa khớp A.");
    Log("Đã xác minh bản sao lưu khớp A trước khi phát lại binlog.");
    dest.Restore(replay);

    Stage(7, "Đối chiếu bản phục hồi với B và kiểm tra nguồn vẫn ở C");
    var d = Check(dest,"D. Sau phục hồi");
    bool ok = b.Email == "tv4ok@example.com" && c.Email == "tv4err@example.com"
        && a.SameCounts(b) && a.SameCounts(c) && c == Snapshot.Read(source) && b == d
        && a.Digest != b.Digest && b.Digest != c.Digest;
    Log(ok ? "PASS | Đích khớp B. Nguồn vẫn ở C." : "FAIL | Xem lại dữ liệu và nhật ký.");
    Report.Write(root, source.Version, ok, file, hash, bytes, timer.ElapsedMilliseconds, target,
        tx, range, [a,b,c,d]);
    Log("Báo cáo: " + Path.Combine(root,"bao-cao.html"));
    if (steps) {
        Console.Write("Nhập P rồi Enter để xem hai kết nối MySQL Workbench, hoặc Enter để đóng: ");
        if (Console.ReadLine()?.Trim().Equals("p",StringComparison.OrdinalIgnoreCase) == true) {
            Console.WriteLine("127.0.0.1 | uni | tv4_view (chỉ đọc). Không chia sẻ mật khẩu tạm.");
            Console.WriteLine($"Nguồn {source.Port} | {source.OpenViewer()}");
            Console.WriteLine($"Đích  {dest.Port} | {dest.OpenViewer()}");
            Console.Write("Chạy Sql/04_XemTrongWorkbench.sql trên cả hai kết nối. Xem xong nhấn Enter để dừng.");
            Console.ReadLine();
        }
    }
    return ok ? 0 : 1;
} catch (Exception ex) {
    Console.Error.WriteLine("LỖI: " + ex.Message);
    return 1;
} finally {
    // Chỉ dọn thư mục riêng vừa tạo, sau khi hai tiến trình đã dừng.
    if (work != null && File.Exists(Path.Combine(work,"source","server.pid")) == false &&
            !File.Exists(Path.Combine(work,"restored","server.pid"))) {
        try { Directory.Delete(work,true); }
        catch (IOException e) { Console.Error.WriteLine("Không dọn được thư mục tạm: " + e.Message); }
    }
}

static string? InputFile(bool demo, string? path) {
    if (demo && path != null) throw new Exception("Chỉ chọn --demo hoặc --file.");
    if (demo) return null;
    if (path == null) {
        string[] files = Directory.Exists("Backup") ? Directory.GetFiles("Backup","*.sql") : [];
        if (files.Length != 1) throw new Exception("Đặt đúng 1 file MySQL .sql vào Backup, chọn --file hoặc dùng --demo.");
        path = files[0];
    }
    if (!File.Exists(path) || !Path.GetExtension(path).Equals(".sql",StringComparison.OrdinalIgnoreCase))
        throw new Exception("Cần file MySQL .sql. Không dùng trực tiếp file .backup của PostgreSQL.");
    return Path.GetFullPath(path);
}
static string SqlFile(string file) => Path.Combine(AppContext.BaseDirectory,"Sql",file);
static void Update(MySqlLab db, string file) {
    if (db.Sql(File.ReadAllText(SqlFile(file))) != "1") throw new Exception($"Cần cập nhật đúng một sinh viên trong {file}.");
}

record Snapshot(string Email,long Departments,long Courses,long Students,long Enrollments,long Grades,long Pending,long Invalid,string Digest)
{
    public long Total => Departments+Courses+Students+Enrollments+Grades;
    public bool SameCounts(Snapshot other) => this == (other with { Email=Email, Digest=Digest });
    public static Snapshot Read(MySqlLab db) {
        string[] row = db.Sql(File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Sql","01_TrangThai.sql"))).Split('\t');
        if (row.Length != 8 || row[0] is "NULL" or "") throw new Exception("Thiếu email của student_id=1.");
        var n = row.Skip(1).Select(long.Parse).ToArray();
        string data = db.Sql("SELECT * FROM students ORDER BY student_id");
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data)));
        return new(row[0],n[0],n[1],n[2],n[3],n[4],n[5],n[6],digest);
    }
}
