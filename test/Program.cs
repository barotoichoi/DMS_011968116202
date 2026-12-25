using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

Console.OutputEncoding = new UTF8Encoding(false);
bool step = args is ["--step"];
int selected = args switch {
    [] or ["--step"] => 0,
    ["--case", "1"] => 1,
    ["--case", "2"] => 2,
    ["--case", "3"] => 3,
    _ => -1
};
if (selected < 0) {
    Console.Error.WriteLine("Cách chạy từ thư mục DMS: dotnet run --project test/TV5.csproj -- [--step | --case 1 | --case 2 | --case 3]");
    return 2;
}

// VS Code và Terminal có thể có thư mục làm việc khác nhau.
DirectoryInfo? project = new(AppContext.BaseDirectory);
while (project != null && !File.Exists(Path.Combine(project.FullName, "TV5.csproj")))
    project = project.Parent;
if (project?.Parent == null) throw new DirectoryNotFoundException("Không tìm thấy test/TV5.csproj.");
string root = project.FullName;
string input = Path.Combine(project.Parent.FullName, "MySQL");
var run = Path.Combine(root, "KetQua", $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}"[..24]);
if (Directory.Exists(run)) throw new IOException("Thư mục này đã có kết quả.");
Directory.CreateDirectory(run);
string logPath = Path.Combine(run, "minh-chung.txt");
using var log = new StreamWriter(logPath, false, new UTF8Encoding(true)) { AutoFlush = true };
using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
// Báo cáo dùng cùng nội dung đã ghi ra Terminal, không mở lần hai tệp log còn đang ghi.
var evidence = new StringBuilder();
void Write(string line) {
    Console.WriteLine(line);
    log.WriteLine(line);
    if (selected != 0) evidence.AppendLine(line);
}
void Check(bool valid, string reason) { if (!valid) throw new Exception(reason); }
void Pause() {
    cancel.Token.ThrowIfCancellationRequested();
    if (step) {
        Console.Write("\nChụp phần TRƯỚC / SỰ CỐ / SAU ở trên. Nhấn Enter để tiếp tục... ");
        if (Console.ReadLine() is null) throw new Exception("Cần chạy --step trong cửa sổ tương tác.");
    }
    cancel.Token.ThrowIfCancellationRequested();
}
string FileHash(string path) {
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream));
}
string Digest(MySqlLab db) {
    // Nội dung 5 bảng, thứ tự cố định theo khóa chính. MySQL xuất dữ liệu dạng batch.
    var rows = db.Sql("SELECT * FROM departments ORDER BY department_id; SELECT * FROM courses ORDER BY course_id; " +
        "SELECT * FROM students ORDER BY student_id; SELECT * FROM enrollments ORDER BY enrollment_id; " +
        "SELECT * FROM grades ORDER BY enrollment_id;");
    return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rows)));
}
string Email(MySqlLab db) => db.Sql("SELECT email FROM students WHERE student_id=1");
string GradeCounts(MySqlLab db) => db.Sql("SELECT (SELECT COUNT(*) FROM grades), " +
    "(SELECT COUNT(*) FROM grades WHERE enrollment_id BETWEEN 1 AND 10), " +
    "(SELECT COUNT(*) FROM enrollments e LEFT JOIN grades g USING(enrollment_id) WHERE g.enrollment_id IS NULL)");
string GradeReport(string counts) {
    var fields = counts.Split('\t');
    return $"grades = {fields[0]} dòng    |    ID 1-10 = {fields[1]} dòng    |    Thiếu điểm = {fields[2]}";
}
string Backup(MySqlLab db, string name) {
    string path = Path.Combine(run,name);
    var pos = db.Position();
    db.Dump(path);
    Check(new FileInfo(path).Length > 0 && db.Position() == pos, "Bản sao rỗng hoặc nguồn đã thay đổi khi sao lưu.");
    Write($"  {name}   |   {new FileInfo(path).Length} byte   |   {pos}");
    Write($"  SHA-256 tệp SQL   {FileHash(path)}");
    return path;
}

// Dùng chung bộ SQL của nhóm. Chỉ đổi chỉ thị chọn schema trong bản nạp tạm.
// MySqlLab đã tạo dms trước khi nạp dữ liệu. Giữ nguyên các email @uni.example.
string Sample(string name) {
    var sql = File.ReadAllText(Path.Combine(input, name));
    if (name == "schema.sql")
        sql = Regex.Replace(sql, @"(?im)^CREATE DATABASE (?:uni|dms)\b[^\r\n;]*;[ \t]*\r?$", "");
    const string use = @"(?im)^USE (?:uni|dms);[ \t]*\r?$";
    Check(Regex.Matches(sql, use).Count == 1, "Không nhận diện được schema trong " + name);
    return Regex.Replace(sql, use, "USE dms;");
}

// Giữ dữ liệu máy chủ và thông tin đăng nhập tạm bên ngoài vùng đồng bộ OneDrive.
var temp = Directory.CreateTempSubdirectory("DMS-TV5-");
try {
    Write($"DMS   |   THÀNH VIÊN 5   |   KIỂM THỬ PHỤC HỒI   |   {DateTimeOffset.Now:dd/MM/yyyy HH:mm:ss zzz}");
    Write("Thư mục kết quả   " + run);
    var mysqlRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "MySQL");
    string[] tools = ["mysql.exe", "mysqld.exe", "mysqldump.exe", "mysqlbinlog.exe"];
    var bin = new[] { "8.4", "8.0" }
        .Select(version => Path.Combine(mysqlRoot, $"MySQL Server {version}", "bin"))
        .FirstOrDefault(dir => tools.All(tool => File.Exists(Path.Combine(dir, tool))))
        ?? throw new FileNotFoundException($"Không tìm thấy bộ công cụ MySQL 8.4 hoặc 8.0 đầy đủ trong {mysqlRoot}. Cần {string.Join(", ", tools)}.");
    Write("Công cụ MySQL   " + bin);
    foreach (string file in new[] {"schema.sql","data.sql"})
        File.WriteAllText(Path.Combine(temp.FullName,file), Sample(file), new UTF8Encoding(false));
    string audit = Sample("check.sql");
    string Audit(MySqlLab db) => db.Sql(audit);
    string AuditSummary(string result) {
        var f = result.Split('\t');
        Check(f.Length == 10, "Cấu trúc kết quả check.sql đã thay đổi.");
        return $"check.sql = {f[9]}  |  Tổng = {f[5]}  |  Bảng khác mẫu = {(f[6].Length==0 ? "không" : f[6])}  |  Lỗi liên kết/điểm = {f[7]}  |  Sai tải học = {f[8]}";
    }
    Write("Nguồn mẫu   DMS_011968116202 / MySQL   |   schema dms trên MySQL tạm.");
    Write("Đang tạo máy chủ thử nghiệm và nạp dữ liệu mẫu...");
    using var src = new MySqlLab(bin,temp.FullName,run,"nguon",51);
    using var dst = new MySqlLab(bin,temp.FullName,run,"phuc-hoi",52);
    src.Start();
    src.Import(Path.Combine(temp.FullName,"schema.sql"));
    src.Import(Path.Combine(temp.FullName,"data.sql"));
    Write($"MySQL {src.Version}   |   Nguồn thử nghiệm 127.0.0.1:{src.Port}/dms   |   binlog ROW");
    var baseline = Audit(src);
    Write("Ban đầu   " + AuditSummary(baseline));
    Check(baseline.EndsWith("\tPASS"), "Dữ liệu ban đầu khác mẫu. Dừng trước khi mô phỏng.");
    var counts = baseline.Split('\t');
    int gradeCount = int.Parse(counts[4]);
    Write($"{counts[0]} khoa   |   {counts[1]} môn   |   {counts[2]} sinh viên   |   {counts[3]} đăng ký   |   {gradeCount} điểm");
    cancel.Token.ThrowIfCancellationRequested();

    string[] Rollback() {
        Write("\n01   SỬA NHẦM EMAIL KHI CHƯA COMMIT   |   ROLLBACK");
        Write("     students.student_id = 2   |   Cả ba truy vấn SELECT chạy trong cùng một kết nối.");
        const string read2 = "SELECT email FROM students WHERE student_id=2;";
        var tx = src.Sql("START TRANSACTION; " + read2 +
            "UPDATE students SET email='nham-tam@example.com' WHERE student_id=2; " + read2 +
            "ROLLBACK; " + read2).Replace("\r","").Split('\n');
        Check(tx.Length == 3, "Thiếu một trong ba lần đọc email.");
        Write($"  TRƯỚC     {tx[0]}");
        Write($"  SỰ CỐ     {tx[1]}   (đã UPDATE, chưa COMMIT)");
        Write($"  SAU       {tx[2]}   (đã ROLLBACK)");
        Check(tx[0] != tx[1] && tx[1] == "nham-tam@example.com" && tx[2] == tx[0] &&
            src.Sql(read2) == tx[0] && Audit(src) == baseline, "Email hoặc dữ liệu sau ROLLBACK chưa khớp.");
        Write("  PASS 01   Email gốc còn nguyên khi đọc lại từ kết nối mới. check.sql = PASS.");
        return tx;
    }

    (string Before, string Missing, string Restored, long Ms) FullRestore() {
        Write("\n02   XÓA NHẦM 10 DÒNG ĐIỂM ĐÃ COMMIT   |   FULL RESTORE");
        Write("     grades.enrollment_id từ 1 đến 10   |   Không có giao dịch hợp lệ sau backup.");
        string full = Backup(src, "02_dms_full.sql");
        string before = GradeCounts(src);
        Check(before == $"{gradeCount}\t10\t0", "Số điểm ban đầu không đúng.");
        Write("  TRƯỚC     " + GradeReport(before));
        string removed = src.Sql("START TRANSACTION; DELETE FROM grades WHERE enrollment_id BETWEEN 1 AND 10; SELECT ROW_COUNT(); COMMIT;");
        string missing = GradeCounts(src);
        string failedAudit = Audit(src);
        Write("  SỰ CỐ     " + GradeReport(missing));
        Write("            " + AuditSummary(failedAudit) + "  (dự kiến)");
        Check(removed=="10" && missing==$"{gradeCount - 10}\t0\t10" && failedAudit.EndsWith("\tgrades\t10\t0\tFAIL"), "Mô phỏng mất điểm chưa đúng.");
        var timer = Stopwatch.StartNew();
        src.Restore(full);
        timer.Stop();
        string restored = GradeCounts(src);
        var fullCheck = Audit(src);
        Write("  SAU       " + GradeReport(restored));
        Write("            " + AuditSummary(fullCheck));
        Check(restored == before && fullCheck == baseline, "Dữ liệu sau Full Restore khác dữ liệu ban đầu.");
        Write($"  PASS 02   Khôi phục đủ 10 điểm. Đã đối chiếu số dòng và tổng CRC32 của 5 bảng. Thời gian nạp lại {timer.ElapsedMilliseconds} ms.");
        return (before, missing, restored, timer.ElapsedMilliseconds);
    }

    (string Original, string Good, string Bad, string Recovered, BinPoint Start, BinPoint Stop,
        BinPoint End, string TargetHash, string FinalHash, long Ms) Pitr() {
        Write("\n03   SỬA NHẦM EMAIL ĐÃ COMMIT   |   PITR BẰNG BINARY LOG");
        Write("     students.student_id = 1   |   Giữ lần sửa đúng sau backup và bỏ lần sửa sai.");
        var before = GradeCounts(src);
        src.Sql("FLUSH BINARY LOGS");
        var start = src.Position();
        string baseSql = Backup(src, "03_dms_full.sql");
        string original = Email(src);
        Check(start == src.Position(), "Nguồn thay đổi khi sao lưu.");
        Write($"  BACKUP    {original}   |   {start}");
        src.Sql("START TRANSACTION; UPDATE students SET email='tv5-ok@example.com' WHERE student_id=1; COMMIT;");
        var stop = src.Position();
        string good = Email(src);
        string targetHash = Digest(src);
        Write($"  TRƯỚC     {good}   |   COMMIT đúng kết thúc ở {stop}");
        Write($"            SHA-256 dữ liệu 5 bảng   {targetHash}");
        src.Sql("START TRANSACTION; UPDATE students SET email='tv5-sai@example.com' WHERE student_id=1; COMMIT;");
        var badEnd = src.Position();
        string bad = Email(src);
        Write($"  SỰ CỐ     {bad}   |   COMMIT sai kết thúc ở {badEnd}");
        Check(good == "tv5-ok@example.com" && bad == "tv5-sai@example.com" &&
              good != original && stop.File == badEnd.File && badEnd.Offset > stop.Offset,
              "Không xác nhận được hai giao dịch.");
        src.Sql("FLUSH BINARY LOGS");
        string replay = Path.Combine(run,"03_phat-lai.sql");
        src.Extract(start, badEnd, Path.Combine(run,"03_doi-chieu-binlog.txt"), decode:true);
        src.Extract(start, stop, replay, decode:false);
        Write($"  PHỤC HỒI  mysqlbinlog --start-position={start.Offset} --stop-position={stop.Offset} {start.File}");
        Write("            Đang khởi tạo máy đích tách riêng...");
        dst.Start();
        Write($"            Máy đích 127.0.0.1:{dst.Port}/dms");
        var timer = Stopwatch.StartNew();
        dst.Restore(baseSql);
        string backupOnly = Email(dst);
        Check(backupOnly == original, "Máy đích chưa trở về mốc backup.");
        Write($"  CHỈ NẠP BACKUP    {backupOnly}   (chưa có lần sửa đúng)");
        dst.Restore(replay);
        timer.Stop();
        string recovered = Email(dst);
        string finalHash = Digest(dst);
        Write($"  SAU       {recovered}   |   Đã phát lại đến hết COMMIT đúng.");
        Write($"            SHA-256 dữ liệu 5 bảng   {finalHash}");
        Check(recovered == good && finalHash == targetHash && Email(src) == bad && GradeCounts(dst)==before,
              "Dữ liệu PITR không khớp thời điểm trước khi ghi sai.");
        Write($"  PASS 03   Dữ liệu 5 bảng khớp mốc trước sự cố. Nạp backup và phát lại mất {timer.ElapsedMilliseconds} ms.");
        return (original, good, bad, recovered, start, stop, badEnd, targetHash, finalHash, timer.ElapsedMilliseconds);
    }

    if (selected == 0) {
        var tx = Rollback();
        Pause();
        var full = FullRestore();
        Pause();
        var pitr = Pitr();
        Report.Save(run, src.Version, int.Parse(counts[5]), src.Port, dst.Port, tx, full.Before, full.Missing, full.Restored, full.Ms,
            pitr.Original, pitr.Good, pitr.Bad, pitr.Recovered, pitr.Start, pitr.Stop, pitr.End,
            pitr.TargetHash, pitr.FinalHash, pitr.Ms);
        Write("\nKẾT QUẢ   3/3 PASS   |   01 ROLLBACK   |   02 FULL RESTORE   |   03 PITR");
    } else {
        switch (selected) {
            case 1: Rollback(); break;
            case 2: FullRestore(); break;
            case 3: Pitr(); break;
        }
        Report.Single(run, selected, evidence.ToString());
        Write($"\nKẾT QUẢ   1/1 PASS   |   Chỉ chạy tình huống {selected:00}");
    }
    Write($"Kết thúc kiểm thử   {DateTimeOffset.Now:dd/MM/yyyy HH:mm:ss zzz}");
    Write("Báo cáo   " + Path.Combine(run,"bao-cao.html"));
    Write("Log   " + logPath);
    return 0;
} catch (Exception e) {
    Write("\nCHƯA HOÀN TẤT   " + e.Message);
    return 1;
} finally {
    // Chỉ dọn đúng thư mục riêng vừa cấp sau khi MySqlLab đã đóng hai máy chủ.
    var tempRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
    if (temp.Exists && temp.Name.StartsWith("DMS-TV5-", StringComparison.Ordinal) &&
        string.Equals(temp.Parent?.FullName, tempRoot, StringComparison.OrdinalIgnoreCase) &&
        (temp.Attributes & FileAttributes.ReparsePoint) == 0) {
        try { temp.Delete(recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
            Write($"Không dọn hết thư mục tạm {temp.FullName}. {e.Message}");
        }
    }
}
