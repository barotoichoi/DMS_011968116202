using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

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
        Console.WriteLine(@"Mặc định chọn bản uni_full_yyyyMMdd_HHmmss.sql mới nhất đã ghi xong trong C:\MySQL_Backup.");
        return 0;
    }
    string? requested = option("--file");
    if (demo && requested != null) throw new Exception("Chỉ chọn --demo hoặc --file.");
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
    string input = Path.Combine(work, "input.sql");
    string? path = demo ? null : CopyInput(requested, input, Log);
    string file = path == null ? "Dữ liệu mẫu nhỏ (--demo)" : Path.GetFileName(path);
    string hash = "";
    bool checkView = false;
    if (path != null) {
        using (var data = File.OpenRead(input)) {
            if (data.Length == 0) throw new Exception("File backup 0 byte. Kiểm tra full_backup.log và chờ TV2 sao lưu thành công.");
            hash = Convert.ToHexString(SHA256.HashData(data));
        }
        checkView = PrepareTeamDump(input, Log);
    }
    Log($"Đầu vào: {file} {hash}");
    source.Start();
    Log($"MySQL {source.Version} | Nguồn 127.0.0.1:{source.Port}/uni | log_bin=ON, binlog_format=ROW");
    if (demo) {
        source.Import(SqlFile("00_Schema.sql"));
        source.Import(SqlFile("00_Demo.sql"));
    } else source.Import(input);
    if (checkView) VerifyView(source, Log);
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
    string target = RecoveryTime.WholeSecondUtc(source.Now());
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
    Log($"Mốc phục hồi: {RecoveryTime.Display(target)} (UTC+7) | {target[..19]} UTC");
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
    if (checkView) VerifyView(dest, Log);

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

// Chỉ sửa bản sao tạm của mysqldump. Không cấp quyền toàn cục cho tv4_import.
static bool PrepareTeamDump(string copy, Action<string> log) {
    var utf8 = new UTF8Encoding(false, true);
    string sql = File.ReadAllText(copy, utf8);
    if (Regex.IsMatch(sql, @"(?im)^USE\s+`?uni_restore_test`?;"))
        throw new Exception("Hãy dùng bản uni_full_*.sql của TV2, không dùng uni_restore_test.sql.");
    if (!sql.StartsWith("-- MySQL dump", StringComparison.Ordinal)) return false;
    if (!Regex.IsMatch(sql, @"(?m)^-- Dump completed on ") && Regex.IsMatch(sql, @"(?m)^-- Current Database: `uni`\r?$"))
        throw new Exception("Thiếu dòng kết thúc bản sao lưu TV2. Kiểm tra file đã ghi xong trước khi chạy.");
    const string view = @"(?m)^/\*!50001 VIEW `bang_diem` AS ";
    bool hasView = Regex.IsMatch(sql,view);
    const string owner = @"(?m)^/\*!50013 DEFINER=`root`@`localhost` SQL SECURITY INVOKER \*/(?=\r?\n/\*!50001 VIEW `bang_diem` AS )";
    if (Regex.IsMatch(sql,owner)) {
        File.WriteAllText(copy,Regex.Replace(sql,owner,"/*!50013 DEFINER=CURRENT_USER SQL SECURITY INVOKER */"),utf8);
        log("Đã đổi DEFINER của bang_diem sang CURRENT_USER trên bản tạm, giữ SQL SECURITY INVOKER.");
    }
    return hasView;
}

static void VerifyView(MySqlLab db, Action<string> log) {
    if (db.Sql("SELECT COUNT(*) FROM information_schema.views WHERE table_schema='uni' AND table_name='bang_diem' AND security_type='INVOKER'") != "1" ||
        db.Sql("SELECT (SELECT COUNT(*) FROM uni.bang_diem) = (SELECT COUNT(*) FROM uni.enrollments)") != "1")
        throw new Exception("View bang_diem thiếu, sai chế độ INVOKER hoặc sai số dòng.");
    log($"Đã kiểm tra view uni.bang_diem trên cổng {db.Port}.");
}

static string CopyInput(string? path, string input, Action<string> log) {
    if (path == null) {
        // Tên file do full_backup.ps1 tạo sắp xếp được trực tiếp theo thời gian.
        const string folder = @"C:\MySQL_Backup";
        foreach (string dir in new[] { folder, "Backup" }) {
            if (!Directory.Exists(dir)) continue;
            var files = Directory.GetFiles(dir, "*.sql");
            var backups = files.Where(f => DateTime.TryParseExact(Path.GetFileName(f),
                "'uni_full_'yyyyMMdd_HHmmss'.sql'", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out _))
                .OrderDescending(StringComparer.Ordinal).ToArray();
            if (backups.Length == 0) {
                if (dir == "Backup" && files.Length == 1) path = files[0];
                continue;
            }
            foreach (string backup in backups) {
                FileStream data;
                try { data = File.OpenRead(backup); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                    log($"Bỏ qua {backup} vì chưa mở được file: {ex.Message}");
                    continue;
                }
                using (data) {
                    if (!CompletedTeamDump(data)) {
                        log($"Bỏ qua {backup} vì file rỗng, chưa ghi xong hoặc sai định dạng backup uni.");
                        continue;
                    }
                    data.Position = 0;
                    using var copy = File.Create(input);
                    data.CopyTo(copy);
                    log($"Tự chọn Full Backup mới nhất đã ghi xong: {Path.GetFullPath(backup)}");
                    return backup;
                }
            }
            throw new Exception($"Chưa có bản uni_full hợp lệ trong {dir}. Kiểm tra full_backup.log hoặc dùng --file.");
        }
        if (path == null)
            throw new Exception($@"Không tìm thấy backup TV2 trong {folder} hoặc Backup. Chạy full_backup.ps1, chọn --file hoặc dùng --demo.");
        log($"Dùng file SQL duy nhất trong Backup: {Path.GetFullPath(path)}");
    }
    if (!File.Exists(path) || !Path.GetExtension(path).Equals(".sql",StringComparison.OrdinalIgnoreCase))
        throw new Exception("Cần file MySQL .sql. Không dùng trực tiếp file .backup của PostgreSQL.");
    File.Copy(path,input);
    return Path.GetFullPath(path);
}

// Kiểm tra đầu và cuối trên cùng file đang mở để tránh nhập bản đang được mysqldump ghi.
static bool CompletedTeamDump(FileStream data) {
    if (data.Length == 0) return false;
    byte[] buffer = new byte[Math.Min(4096, data.Length)];
    data.ReadExactly(buffer);
    string header = Encoding.ASCII.GetString(buffer);
    if (!header.StartsWith("-- MySQL dump", StringComparison.Ordinal) ||
        !Regex.IsMatch(header, @"(?m)^-- Current Database: `uni`\r?$")) return false;
    data.Position = data.Length - buffer.Length;
    data.ReadExactly(buffer);
    return Regex.IsMatch(Encoding.ASCII.GetString(buffer),
        @"(?m)^-- Dump completed on \d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\s*\z");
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
