using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Net;
using System.Globalization;
using System.Security.Cryptography;
sealed class Lab : IDisposable
{
    public object gate = new();
    public MySqlLab src;
    public Student[] list = [];
    public int which, stage, id;
    public bool batch, batchDone, busy, cancel;
    public string status = "idle", text = "", clock = "", phase = "", version = "";
    public long revision = DateTime.UtcNow.Ticks / 10000;
    public Dictionary<int, object> results = new();
    public Dictionary<int, string> reports = new();
    public int[] affected = [];
    public string? summary;
    string bin, work, root = "", store, original = "";
    Student[] baseline = [];
    public string CatalogJson { get; }
    public string ResetSampleJson { get; }
    public DateTime last = DateTime.UtcNow;
    public Lab(string userDir)
    {
        bin = Data.FindBin();
        work = Directory.CreateTempSubdirectory("UniDesk-").FullName;
        Directory.CreateDirectory(Path.Combine(work, "temp"));
        store = Path.Combine(userDir, "students.json");
        src = new MySqlLab(bin, work, "source", 51);
        try
        {
            src.Start(); version = src.Version;
            // Máy chủ riêng đã tạo uni. Chỉ bỏ lệnh CREATE DATABASE trong bản nạp tạm.
            var schema = File.ReadAllText("Sql/schema.sql");
            schema = System.Text.RegularExpressions.Regex.Replace(schema, @"(?im)^CREATE DATABASE uni\b[^;\r\n]*;", "");
            var schemaFile = Path.Combine(work, "temp", "schema.sql");
            File.WriteAllText(schemaFile, schema);
            src.Import(schemaFile);
            src.Import(Path.GetFullPath("Sql/data.sql"));
            if (!src.Sql(File.ReadAllText("Sql/check.sql")).EndsWith("\tPASS")) throw new Exception("Bộ dữ liệu ban đầu không khớp.");
            // Lưu bộ mẫu cho nút đặt lại trước khi nạp các chỉnh sửa trên máy.
            ResetSampleJson = JsonSerializer.Serialize(Data.Read(src));
            CatalogJson = JsonSerializer.Serialize(new
            {
                dep = src.Sql("SELECT department_name FROM departments ORDER BY department_id").Replace("\r", "").Split('\n'),
                courses = src.Sql("SELECT course_id,course_code,course_name,credits,department_id FROM courses ORDER BY course_id")
               .Replace("\r", "").Split('\n').Select(row =>
               {
                   var c = row.Split('\t');
                   return new object[] { int.Parse(c[0]), c[1], c[2], int.Parse(c[3]), int.Parse(c[4]) };
               })
            });
            if (File.Exists(store)) Data.Write(src, JsonSerializer.Deserialize<Student[]>(File.ReadAllText(store))!);
            list = Data.Read(src);
        }
        catch { Dispose(); throw; }
    }
    public void Dispose()
    {
        src.Dispose();
        if (!File.Exists(Path.Combine(src.Data, "server.pid"))) Directory.Delete(work, true);
    }
    void Persist(Student[] rows) { File.WriteAllText(store + ".tmp", JsonSerializer.Serialize(rows)); File.Move(store + ".tmp", store, true); }
    public void Save(Change c)
    {
        if (busy || c.revision != revision) throw new Exception("Dữ liệu đã thay đổi hoặc đang chạy kịch bản. Hãy kiểm tra lại.");
        try { Data.Write(src, c.list); var data = Data.Read(src); Persist(data); list = data; revision++; phase = ""; affected = []; }
        catch { Data.Write(src, list); throw; }
    }
    public object State() => new { which, stage, id, batch, batchDone, busy, status, text, results, version, phase, affected, revision, list };
    public void Start(int n)
    {
        if (busy) throw new Exception("Đang chạy một kịch bản.");
        batch = n == 0; batchDone = false; summary = null; if (batch) { reports.Clear(); results.Clear(); }
        busy = true; cancel = false; baseline = list;
        Begin(n == 0 ? 1 : n);
        Task.Run(Execute);
    }
    void Begin(int n)
    {
        which = n; stage = 0; id++; results.Remove(n); reports.Remove(n);
        root = Path.Combine("KetQua", $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}"[..24]);
        Directory.CreateDirectory(root);
        text = ""; status = "running"; affected = []; phase = ""; revision++;
    }
    public void Next(int run, int step, string time)
    {
        if (batch || run != id || step != stage || !(status is "ready" or "time")) throw new Exception("Bước đã thay đổi.");
        clock = time; status = "running"; Monitor.PulseAll(gate);
    }
    public void Stop() { if (!busy) return; cancel = true; status = "stopping"; Monitor.PulseAll(gate); }
    void Guard() { if (cancel) throw new OperationCanceledException(); }
    void Log(string line)
    {
        lock (gate) { text += line + "\n"; File.AppendAllText(Path.Combine(root, "minh-chung.txt"), line + "\n"); }
    }
    string Pause(string mode = "ready")
    {
        lock (gate)
        {
            Guard(); clock = ""; status = mode;
            if (batch) Monitor.Wait(gate, 1150);
            else while (!cancel && status == mode)
            {
                Monitor.Wait(gate, 1000);
                if (DateTime.UtcNow - last > TimeSpan.FromMinutes(15)) cancel = true;
            }
            Guard(); status = "running"; return clock;
        }
    }
    void Stage(int n, string title)
    {
        if (n > 1 && !(which == 3 && n == 6)) Pause();
        lock (gate) { Guard(); stage = n; Log($"[{n}/{(which == 1 ? 4 : which == 2 ? 5 : 7)}] {title}"); }
    }
    void Publish(string mark, MySqlLab? db = null, string? email = null)
    {
        var data = Data.Read(db ?? src);
        if (email != null) { int idx = Array.FindIndex(data, x => x.id == 2); data[idx] = data[idx] with { email = email }; }
        lock (gate) { Guard(); list = data; revision++; phase = mark; }
    }
    void Check(bool ok, string error) { if (!ok) throw new Exception(error); }
    void Execute()
    {
        try
        {
            while (true)
            {
                original = Data.Digest(src);
                if (which == 1) Rollback(); else if (which == 2) Full(); else Pitr();
                lock (gate)
                {
                    Guard(); var current = Data.Read(src);
                    Check(JsonSerializer.Serialize(current) == JsonSerializer.Serialize(list), "Giao diện và MySQL chưa khớp.");
                    Persist(current);
                    var result = new { which, stage, id, text, status = "done" };
                    results[which] = result; reports[which] = root;
                    Report(false);
                    if (batch && which < 3) { Begin(which + 1); continue; }
                    if (batch) { Report(true); batchDone = true; }
                    status = "done"; batch = false; busy = false; revision++; break;
                }
            }
        }
        catch (Exception e)
        {
            lock (gate)
            {
                try { Data.Write(src, baseline); list = Data.Read(src); Persist(list); phase = ""; affected = []; }
                catch (Exception x) { Log("Không thể đặt lại: " + x.Message); }
                Log(cancel ? "Đã dừng và hoàn lại trạng thái trước khi chạy." : "Lỗi: " + e.Message);
                status = cancel ? "stopped" : "error"; busy = batch = false; revision++;
            }
        }
    }
    void Report(bool all)
    {
        var file = Path.Combine(root, all ? "tong-hop.html" : "bao-cao.html");
        string h = "<meta charset=utf-8><title>UniDesk · Báo cáo MySQL</title><style>body{max-width:940px;margin:40px auto;font:15px/1.6 Segoe UI;color:#203056}h1{color:#5945db}b{color:teal}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#f4f5fa;padding:18px}section{break-inside:avoid}@media print{button{display:none}}</style><button onclick='print()'>In / Lưu PDF</button><h1>UniDesk · Sao lưu và phục hồi</h1><b>" + (all ? "3/3" : "1/1") + " PASS</b> · MySQL " + version + " · " + DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
        foreach (var i in all ? new[] { 1, 2, 3 } : new[] { which })
        {
            var name = new[] { "", "Rollback", "Full Restore", "Point-in-Time Recovery" }[i];
            h += $"<section><h2>0{i} · {name}</h2><pre>" + WebUtility.HtmlEncode(File.ReadAllText(Path.Combine(reports[i], "minh-chung.txt"))) + "</pre></section>";
        }
        File.WriteAllText(file, h); if (all) summary = file;
    }
    void Intro()
    {
        Log($"MySQL {version} · uni · {baseline.Length} sinh viên · {baseline.Sum(s => s.marks.Count)} dòng điểm");
        Log("SHA-256 của 5 bảng trước khi chạy: " + original);
    }
    void Rollback()
    {
        Stage(1, "Đọc email gốc"); Intro();
        Check(list.Any(x => x.id == 2), "Thiếu SV00002. Hãy đặt lại dữ liệu mẫu.");
        affected = [2]; string read = "SELECT email FROM students WHERE student_id=2;";
        var info = src.Session();
        info.RedirectStandardInput = info.RedirectStandardOutput = info.RedirectStandardError = true;
        info.StandardOutputEncoding = Encoding.UTF8;
        using var cli = Process.Start(info)!;
        var err = cli.StandardError.ReadToEndAsync();
        string Query(string sql)
        {
            cli.StandardInput.WriteLine(sql); cli.StandardInput.Flush();
            return cli.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(12)).GetAwaiter().GetResult() ?? throw new Exception(err.GetAwaiter().GetResult());
        }
        try
        {
            var start = Query("START TRANSACTION; " + read); Check(start == src.Sql(read), "Email gốc không khớp.");
            Log("Trước: " + start); Publish("before");
            Stage(2, "Sửa nhầm email trong giao dịch đang mở");
            var wrong = Query("UPDATE students SET email='nham-tam@example.com' WHERE student_id=2; " + read);
            Check(wrong == "nham-tam@example.com" && start != wrong && src.Sql(read) == start, "Không thể xác nhận thay đổi tạm thời. Kiểm tra email mẫu.");
            Log("Sự cố: " + wrong); Log("Kết nối khác vẫn đọc được " + start + " vì chưa COMMIT.");
            Publish("wrong", src, wrong);
            Stage(3, "ROLLBACK trên chính kết nối đã UPDATE");
            var after = Query("ROLLBACK; " + read); Check(after == start, "Email không khớp sau ROLLBACK.");
            Log("Sau: " + after); Publish("restored");
            Stage(4, "Kiểm tra từ kết nối mới");
            Check(src.Sql(read) == start && Data.Digest(src) == original, "Email hoặc nội dung 5 bảng chưa khớp.");
            Log("Kết nối mới: " + start + " · SHA-256 khớp cả 5 bảng."); Log("PASS | Hoàn tác thành công.");
        }
        finally { cli.StandardInput.Close(); if (!cli.WaitForExit(3000)) cli.Kill(); }
    }
    void Full()
    {
        Stage(1, "Kiểm tra bảng điểm"); Intro();
        int Count() => int.Parse(src.Sql("SELECT COUNT(*) FROM grades"));
        int before = Count();
        var rows = src.Sql("SELECT e.enrollment_id,e.student_id FROM enrollments e JOIN grades g USING(enrollment_id) ORDER BY e.enrollment_id LIMIT 10").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('\t')).ToArray();
        Check(rows.Length == 10, "Cần ít nhất 10 điểm để chạy. Hãy đặt lại dữ liệu mẫu.");
        var ids = string.Join(",", rows.Select(r => int.Parse(r[0])));
        affected = rows.Select(r => int.Parse(r[1])).Distinct().ToArray();
        Log($"Trước: {before} dòng điểm"); Log("Mã đăng ký: " + ids); Publish("before");
        Stage(2, "Tạo bản sao đầy đủ");
        var dump = Path.Combine(root, "base.sql"); var pos = src.Position(); src.Dump(Path.GetFullPath(dump));
        var size = new FileInfo(dump).Length;
        Check(size > 0 && src.Position() == pos, "Bản sao không hợp lệ.");
        Log($"Đã lưu: base.sql · {size:N0} byte · {pos}");
        Stage(3, "Xóa 10 dòng điểm và COMMIT");
        var removed = src.Sql($"START TRANSACTION; DELETE FROM grades WHERE enrollment_id IN ({ids}); SELECT ROW_COUNT(); COMMIT;");
        int missing = Count();
        Check(removed == "10" && missing == before - 10 && src.Sql($"SELECT COUNT(*) FROM grades WHERE enrollment_id IN ({ids})") == "0", "Không xác nhận được số điểm đã xóa.");
        Log($"Sự cố: {missing} dòng điểm"); Log("10 đăng ký thiếu điểm · Số sinh viên không đổi."); Publish("wrong");
        Stage(4, "Nạp lại bản sao đầy đủ");
        var timer = Stopwatch.StartNew(); src.Restore(Path.GetFullPath(dump)); timer.Stop();
        int after = Count(); Check(after == before, "Phục hồi thiếu điểm.");
        Log($"Sau: {after} dòng điểm"); Log($"Đã nạp base.sql trong {timer.ElapsedMilliseconds} ms."); Publish("restored");
        Stage(5, "Đối chiếu toàn bộ 5 bảng");
        Check(Data.Digest(src) == original, "Nội dung 5 bảng chưa khớp.");
        Log("SHA-256 khớp cả 5 bảng · " + original); Log("PASS | Khôi phục đủ 10 dòng điểm.");
    }
    void Pitr()
    {
        Stage(1, "Đọc dữ liệu ứng dụng"); Intro(); affected = [1];
        Check(list.Any(x => x.id == 1), "Thiếu SV00001. Hãy đặt lại dữ liệu mẫu.");
        string Read(MySqlLab db, string label)
        {
            string value = db.Sql("SELECT email FROM students WHERE student_id=1");
            Log($"{label} | student_id=1 | {value} | {list.Length} sinh viên");
            return value;
        }
        var a = Read(src, "A. Ban đầu"); Publish("before");
        Stage(2, "Tạo Full Backup");
        src.Sql("FLUSH BINARY LOGS"); var start = src.Position();
        string PathOf(string file) => Path.GetFullPath(Path.Combine(root, file));
        string dump = PathOf("base.sql"); src.Dump(dump);
        long size = new FileInfo(dump).Length; Check(size > 0 && src.Position() == start, "Bản sao không nhất quán.");
        Log($"mysqldump --single-transaction | {size:N0} byte | {start}");
        Stage(3, "Ghi email hợp lệ");
        var good = a == "tv4ok@example.com" ? "tv4new@example.com" : "tv4ok@example.com";
        Check(src.Sql($"START TRANSACTION; UPDATE students SET email='{good}' WHERE student_id=1; SELECT ROW_COUNT(); COMMIT;") == "1", "Không cập nhật được SV00001.");
        var bEnd = src.Position(); var b = Read(src, "B. Trước sự cố"); var bhash = Data.Digest(src); Publish("valid");
        Thread.Sleep(1150); var target = RecoveryTime.WholeSecondUtc(src.Now()); Log("Mốc gợi ý (giờ Việt Nam): " + RecoveryTime.Display(target));
        Stage(4, "Ghi nhầm email");
        Thread.Sleep(1150);
        Check(src.Sql($"START TRANSACTION; UPDATE students SET email='tv4err@example.com' WHERE student_id=1 AND email='{good}'; SELECT ROW_COUNT(); COMMIT;") == "1", "Không tạo được sự cố.");
        var cEnd = src.Position(); var c = Read(src, "C. Sau sự cố"); Publish("wrong");
        Stage(5, "Xác định điểm dừng từ binlog");
        src.Sql("FLUSH BINARY LOGS"); src.Extract(start, cEnd, PathOf("decoded.txt"), true);
        var tx = Binlog.ReadCommits(PathOf("decoded.txt"));
        Check(tx.Count == 2 && tx[0].End == bEnd.Offset && tx[1].End == cEnd.Offset && Binlog.StopAt(start, tx, target) == bEnd, "Không xác nhận được hai giao dịch.");
        foreach (var t in tx) Log($"COMMIT {RecoveryTime.Display(t.Utc)} (UTC+7) | end_log_pos={t.End}");
        while (true)
        {
            Log("Mốc bạn chọn (Q để dừng): ");
            string input = Pause("time"); if (input == "") break;
            if (TimeOnly.TryParseExact(input, "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                var day = DateTime.ParseExact(RecoveryTime.Display(target), "dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture).Date;
                var proposed = RecoveryTime.WholeSecondUtc(new DateTimeOffset(day + time.ToTimeSpan(), TimeSpan.FromHours(7)).ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss.ffffffzz", CultureInfo.InvariantCulture));
                if (Binlog.StopAt(start, tx, proposed) == bEnd && string.CompareOrdinal(proposed, tx[0].Utc) > 0) { target = proposed; break; }
            }
            Log("Mốc không hợp lệ.");
        }
        var range = $"--start-position={start.Offset} --stop-position={bEnd.Offset} {start.File}";
        Log("Mốc phục hồi: " + RecoveryTime.Display(target) + " (UTC+7)"); Log("mysqlbinlog " + range);
        File.WriteAllText(PathOf("binlog.txt"), $"UTC: {target}\nB: {tx[0].Utc} {bEnd}\nC: {tx[1].Utc} {cEnd}\nmysqlbinlog {range}");
        Stage(6, "Nạp bản sao và phát lại giao dịch đúng");
        src.Extract(start, bEnd, PathOf("replay.sql"), false);
        using var dst = new MySqlLab(bin, work, "restored" + id, 42); dst.Start(); Log($"Đích 127.0.0.1:{dst.Port}/uni");
        dst.Restore(dump); Check(Data.Digest(dst) == original, "Bản sao chưa khớp A."); Log("Đã xác minh bản sao khớp A.");
        dst.Restore(PathOf("replay.sql")); Check(Data.Digest(dst) == bhash, "Phát lại chưa khớp B."); Publish("restored", dst);
        Stage(7, "Xác nhận kết quả và áp dụng vào ứng dụng");
        var d = Read(dst, "D. Sau phục hồi");
        Check(d == b && b == good && c == "tv4err@example.com" && src.Sql("SELECT email FROM students WHERE student_id=1") == c, "Đối chiếu thất bại.");
        Log("Máy đích khớp B và nguồn vẫn ở C trước khi áp dụng.");
        src.Restore(dump); src.Restore(PathOf("replay.sql"));
        Check(Data.Digest(src) == bhash, "Ứng dụng chưa khớp bản phục hồi."); Publish("restored");
        Log("SHA-256 của 5 bảng sau phục hồi: " + bhash); Log("PASS | Đã áp dụng dữ liệu phục hồi vào UniDesk.");
    }
}
