using System.Text;
using Npgsql;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

Console.OutputEncoding = Encoding.UTF8;
using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
bool steps = args.Contains("--step"), keep = args.Contains("--keep");
int opt = Array.IndexOf(args, "--bin");
if (!OperatingSystem.IsWindows()) { Console.WriteLine("Bản thực hành này dùng Windows."); return 1; }
if (opt >= 0 && opt+1 >= args.Length) { Console.WriteLine("Thiếu đường dẫn bin."); return 1; }

PgLab? lab = null;
int exitCode = 1;
try {
    string path = InputFile(args);
    Console.WriteLine("File TV2: " + path);
    using var input = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    byte[] header = new byte[5];
    if (input.Read(header) != 5 || !header.AsSpan().SequenceEqual("PGDMP"u8))
        throw new Exception("File không phải archive Custom của pg_dump. Kiểm tra file TV2 hoặc giải nén ZIP trước.");
    input.Position = 0;
    string sha = Convert.ToHexString(SHA256.HashData(input));
    input.Position = 0;
    lab = new PgLab(opt < 0 ? null : args[opt+1]);
    Console.WriteLine("Kết quả: " + lab.Root);
    using var file = new StreamWriter(Path.Combine(lab.Root,"minh-chung.txt"),false, new UTF8Encoding(true)) { AutoFlush = true };
    void Log(string s) { Console.WriteLine(s); file.WriteLine(s); }
    void Stage(int n, string title) {
        cancel.Token.ThrowIfCancellationRequested();
        if (steps && n > 1) { Console.Write("Nhấn Enter để tiếp tục..."); Console.ReadLine(); }
        cancel.Token.ThrowIfCancellationRequested();
        Log($"\n[{n}/7] {title}");
    }
    void Show(string name, Snapshot state) {
        Log($"{name} | student_id=1 | {state.Email} | {state.Total:N0} dòng");
        Log($"departments={state.Departments}, courses={state.Courses}, students={state.Students}, enrollments={state.Enrollments}, grades={state.Grades}");
        Log($"pending_grades={state.Pending}, invalid_references={state.Invalid}, students_digest={state.Digest}");
    }

    Stage(1, "Kiểm tra file TV2 và nhập dữ liệu vào cụm PostgreSQL 19 riêng");
    string version = lab.Tool("postgres", "--version");
    Log(version);
    if (!Regex.IsMatch(version, @"\b19(\.|\s|$)"))
        throw new Exception("Cần bộ công cụ PostgreSQL 19. Dùng --bin để chỉ đúng thư mục.");
    Log($"Archive: {Path.GetFileName(path)} | {input.Length:N0} bytes | SHA256: {sha}");
    var copy = Path.Combine(lab.Scratch,"tv2.backup");
    using (var tmp = File.Create(copy)) input.CopyTo(tmp);
    var toc = lab.Tool("pg_restore","-Fc","--list",copy);
    foreach (var table in new[]{"departments","courses","students","enrollments","grades"})
        if (!Regex.IsMatch(toc, @"\bTABLE public " + table + @"\s") ||
            !Regex.IsMatch(toc, @"\bTABLE DATA public " + table + @"\s"))
            throw new Exception($"Thiếu bảng hoặc dữ liệu public.{table}. Cần bản Custom đầy đủ của uni do TV2 gửi.");
    Log("Đủ cấu trúc và mục dữ liệu của 5 bảng trong danh mục backup.");
    lab.Init();
    var importTimer = Stopwatch.StartNew();
    lab.Import(copy);
    importTimer.Stop();
    Log($"pg_restore OK | {importTimer.ElapsedMilliseconds} ms");
    using var source = lab.Open();
    using var app = lab.Open(owner:true);
    Log($"Nguồn: 127.0.0.1:{lab.Port} / {PgLab.Db}");
    Log("wal_level = " + Scalar(source,"SHOW wal_level") + " | archive_mode = " + Scalar(source,"SHOW archive_mode"));
    var a = Read(app);
    Show("A. Dữ liệu ban đầu",a);
    if (a.Invalid != 0) throw new Exception("Dữ liệu đầu vào có tham chiếu không hợp lệ. Kiểm tra lại với TV2.");
    if (a.Email is "tv4ok@example.com" or "tv4err@example.com")
        throw new Exception("Email gốc trùng giá trị thử nghiệm, cần bản sao lưu ban đầu của TV2.");
    if (!a.MatchesReadme) Log("Lưu ý: số liệu khác README TV2. Sử dụng số liệu thực tế của file làm mốc.");

    Stage(2, "Tạo bản sao lưu vật lý và kiểm tra bằng pg_verifybackup");
    var sw = Stopwatch.StartNew();
    lab.BaseBackup();
    sw.Stop();
    long size = Directory.EnumerateFiles(lab.Backup,"*",SearchOption.AllDirectories).Sum(f=>new FileInfo(f).Length);
    Log($"pg_basebackup + pg_verifybackup OK | {size:N0} bytes | {sw.ElapsedMilliseconds} ms");
    Stage(3, "Cập nhật email hợp lệ, COMMIT rồi chọn mốc phục hồi");
    RunTransaction(app,"02_GiaoDichDung.sql",1);
    var b = Read(app);
    Show("B. Trước sự cố",b);
    string valid = TimeAtServer(source);
    Thread.Sleep(1100);
    string target = TimeAtServer(source);
    Log("Sau COMMIT hợp lệ (UTC): " + valid);
    Log("recovery_target_time   : " + target);

    Stage(4, "Mô phỏng ghi đè sai email và COMMIT trên cụm nguồn tạm");
    Thread.Sleep(1100);
    var beforeError = TimeAtServer(source);
    RunTransaction(app,"03_SuCo.sql",1);
    string afterError = TimeAtServer(source);
    Log("Trước ghi sai (UTC)    : " + beforeError);
    Log("Sau COMMIT sai (UTC)   : " + afterError);
    var c = Read(app);
    Show("C. Sau sự cố", c);

    Stage(5, "Đóng đoạn WAL và đợi PostgreSQL lưu trữ xong");
    string segment = Scalar(source,"SELECT pg_walfile_name(pg_current_wal_flush_lsn())");
    Scalar(source,"SELECT pg_switch_wal()::text");
    string marker = Path.Combine(lab.Source, "pg_wal", "archive_status",segment + ".done");
    string walFile = Path.Combine(lab.Archive,segment);
    if (!SpinWait.SpinUntil(() => File.Exists(marker) && File.Exists(walFile), TimeSpan.FromSeconds(35)))
        throw new Exception("Chưa lưu xong WAL, kiểm tra archive_command trong source.log.");
    Log($"WAL: {segment} | {new FileInfo(walFile).Length:N0} bytes");

    Stage(6, "Phục hồi bản sao từ base backup + WAL đến đúng thời điểm đã chọn");
    lab.Recover(target);
    using var restored = lab.OpenAfterRecovery();
    Log($"Đích: 127.0.0.1:{lab.RestorePort} / {PgLab.Db}");
    string recovering = Scalar(restored,"SELECT pg_is_in_recovery()::text");
    Log("pg_is_in_recovery() = " + recovering);

    Stage(7, "So sánh email, dữ liệu students, số dòng và quan hệ của 5 bảng");
    using var dest = lab.Open(restored:true, owner:true);
    var d = Read(dest);
    Show("D. Sau phục hồi",d);
    bool ok = b.Email == "tv4ok@example.com" && c.Email == "tv4err@example.com"
        && a.SameCounts(b) && a.SameCounts(c) && c == Read(app) && b == d
        && a.Digest != b.Digest && b.Digest != c.Digest && recovering == "false"
        && string.CompareOrdinal(valid,target)<0 && string.CompareOrdinal(target,beforeError)<0;
    Log(ok ? "PASS | Đích khớp mốc B. Nguồn vẫn ở trạng thái C." : "FAIL | Kiểm tra lại log.");
    Report.Write(lab.Root, version, ok, Path.GetFileName(path), sha, input.Length, importTimer.ElapsedMilliseconds,
        size, sw.ElapsedMilliseconds, segment, valid, target, beforeError, afterError, a, b, c, d);
    Log("Báo cáo: bao-cao.html");
    if (steps) {
        Console.WriteLine("Hai cụm vẫn chạy. Nhập P rồi Enter nếu muốn xem mật khẩu tạm cho pgAdmin, hoặc Enter để đóng.");
        if (Console.ReadLine()?.Trim().Equals("p",StringComparison.OrdinalIgnoreCase) == true) {
            Console.WriteLine($"127.0.0.1 | Nguồn {lab.Port} | Đích {lab.RestorePort} | {PgLab.Db} | {PgLab.Owner}");
            Console.WriteLine("Mật khẩu tạm, không chia sẻ: " + lab.OwnerPassword);
            Console.Write("Xem xong, đóng kết nối pgAdmin rồi nhấn Enter để dừng hai cụm."); Console.ReadLine();
        }
    }
    exitCode = ok ? 0 : 1;
} catch (Exception ex) {
    Console.Error.WriteLine("LỖI: " + ex.Message);
    if (lab != null) File.WriteAllText(Path.Combine(lab.Root,"error.txt"),ex.Message);
} finally {
    if (lab != null) {
        try { lab.Finish(keep); }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); exitCode = 1; }
        Console.WriteLine("Minh chứng: " + lab.Root);
    }
}
return exitCode;

static string Sql(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Sql",name));
static string Scalar(NpgsqlConnection db, string sql) {
    using var cmd = new NpgsqlCommand(sql,db);
    return (string)cmd.ExecuteScalar()!;
}
static string TimeAtServer(NpgsqlConnection db) =>
    Scalar(db, "SELECT to_char(clock_timestamp() AT TIME ZONE 'UTC','YYYY-MM-DD HH24:MI:SS.US') || '+00'");

static void RunTransaction(NpgsqlConnection db, string name, int expected) {
    using var tx = db.BeginTransaction();
    using var cmd = new NpgsqlCommand(Sql(name),db,tx);
    if (cmd.ExecuteNonQuery() != expected) throw new Exception("Sai số dòng. Hủy giao dịch " + name);
    tx.Commit();
}
static Snapshot Read(NpgsqlConnection db) {
    using var cmd = new NpgsqlCommand(Sql("01_TrangThai.sql"),db);
    using var reader = cmd.ExecuteReader();
    if (!reader.Read() || reader.IsDBNull(0)) throw new Exception("Không tìm thấy email của student_id=1 trong bảng students.");
    return new(reader.GetString(0),reader.GetInt64(1),reader.GetInt64(2),reader.GetInt64(3),
        reader.GetInt64(4), reader.GetInt64(5),reader.GetInt64(6),reader.GetInt64(7),reader.GetString(8));
}
static string InputFile(string[] args) {
    int idx = Array.IndexOf(args,"--file");
    if (idx >= 0) {
        if (idx+1 >= args.Length || !File.Exists(args[idx+1])) throw new Exception("Không tìm thấy file sau --file.");
        return Path.GetFullPath(args[idx+1]);
    }
    string dir = Path.GetFullPath("Backup");
    Directory.CreateDirectory(dir);
    string[] files = Directory.GetFiles(dir,"*.backup");
    if (files.Length == 0) throw new Exception($"Chưa có file. Chép file .backup của TV2 vào {dir} rồi chạy lại.");
    if (files.Length > 1) throw new Exception("Có nhiều file .backup trong Backup. Chỉ để một file hoặc chọn bằng --file.");
    return files[0];
}
record Snapshot(string Email,long Departments,long Courses,long Students,long Enrollments,long Grades,long Pending,long Invalid,string Digest) {
    public long Total => Departments+Courses+Students+Enrollments+Grades;
    public bool MatchesReadme => Departments==5 && Courses==200 && Students==49000 && Enrollments==490000 &&
        Grades==460795 && Pending==29205 && Invalid==0;
    public bool SameCounts(Snapshot other) => (this with { Email=other.Email,Digest=other.Digest })==other;
}
