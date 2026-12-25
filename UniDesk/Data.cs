using System.Text;
using System.Text.Json;
using System.Globalization;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
record Mark(int c, int t, decimal a, decimal b);
record Student(int id, string name, string email, int year, int dept, List<Mark> marks);
record Change(long revision, Student[] list);
static class Data
{
    public static string FindBin()
    {
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string[] folders = [Environment.GetEnvironmentVariable("UNIDESK_MYSQL_BIN") ?? "", Path.Combine(pf, "MySQL", "MySQL Server 8.4", "bin"), Path.Combine(pf, "MySQL", "MySQL Server 8.0", "bin"), .. (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')];
        foreach (var f in folders.Where(Path.IsPathFullyQualified).Distinct())
        {
            string[] tools = ["mysql", "mysqld", "mysqldump", "mysqlbinlog"];
            if (!tools.All(t => File.Exists(Path.Combine(f, t + ".exe")))) continue;
            var p = new ProcessStartInfo(Path.Combine(f, "mysqld.exe"), "--no-defaults --version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
            using var exe = Process.Start(p)!; if (!exe.WaitForExit(5000)) { exe.Kill(); continue; }
            string ver = exe.StandardOutput.ReadToEnd();
            if (ver.Contains("MariaDB", StringComparison.OrdinalIgnoreCase)) continue;
            var m = Regex.Match(ver, @"\bVer\s+(8\.(?:0|4)\.\d+)");
            if (m.Success && Version.Parse(m.Groups[1].Value) >= new Version(8, 0, 16)) return f;
        }
        throw new Exception("Cần MySQL Server 8.4 hoặc 8.0 từ 8.0.16, có đủ mysql, mysqld, mysqldump và mysqlbinlog. Nếu cài ở nơi khác, đặt UNIDESK_MYSQL_BIN trỏ đến thư mục bin.");
    }
    public static Student[] Read(MySqlLab db)
    {
        var list = new Dictionary<int, Student>();
        var lines = db.Sql("SELECT s.student_id,HEX(s.full_name),HEX(s.email),s.admission_year,s.department_id,e.course_id,e.semester,g.midterm,g.final_exam FROM students s LEFT JOIN enrollments e USING(student_id) LEFT JOIN grades g USING(enrollment_id) ORDER BY s.student_id,e.semester;");
        foreach (var line in lines.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var a = line.TrimEnd('\r').Split('\t'); int id = int.Parse(a[0]);
            string Decode(int i) => Encoding.UTF8.GetString(Convert.FromHexString(a[i]));
            if (!list.TryGetValue(id, out var s)) list.Add(id, s = new Student(id, Decode(1), Decode(2), int.Parse(a[3]), int.Parse(a[4]), []));
            if (a[7] != "NULL") s.marks.Add(new Mark(int.Parse(a[5]), int.Parse(a[6]), decimal.Parse(a[7], CultureInfo.InvariantCulture), decimal.Parse(a[8], CultureInfo.InvariantCulture)));
        }
        return list.Values.ToArray();
    }
    public static void Write(MySqlLab db, Student[] list)
    {
        if (list.Length > 5000) throw new Exception("Giới hạn 5.000 hồ sơ trong bản thử.");
        var sql = new StringBuilder("SET NAMES utf8mb4;\nSTART TRANSACTION;\nDELETE FROM grades;\nDELETE FROM enrollments;\nDELETE FROM students;\n");
        string Hex(string v) => "CONVERT(0x" + Convert.ToHexString(Encoding.UTF8.GetBytes(v)) + " USING utf8mb4)";
        foreach (var s in list)
        {
            if (s.id is <= 0 or > 999999999 || string.IsNullOrWhiteSpace(s.name) || s.name.Length > 100 || s.email.Length > 120 || !Regex.IsMatch(s.email, @"^[^\s@]+@[^\s@]+$") || s.year is < 2000 or > 2025 || s.dept is < 1 or > 5 || s.marks.Count > 2) throw new Exception("Hồ sơ không hợp lệ.");
            sql.AppendLine($"INSERT INTO students VALUES ({s.id},{Hex(s.name)},{Hex(s.email)},{s.year},{s.dept});");
            foreach (var m in s.marks)
            {
                if (m.t is < 1 or > 2 || m.c != (s.dept - 1) * 2 + m.t || m.a is < 0 or > 10 || m.b is < 0 or > 10 || Math.Round(m.a, 1) != m.a || Math.Round(m.b, 1) != m.b) throw new Exception("Điểm hoặc học phần không hợp lệ.");
                int eid = (s.id - 1) * 2 + m.t;
                sql.AppendLine($"INSERT INTO enrollments VALUES ({eid},{s.id},{m.c},2025,{m.t});");
                sql.AppendLine(FormattableString.Invariant($"INSERT INTO grades(enrollment_id,midterm,final_exam) VALUES ({eid},{m.a},{m.b});"));
            }
        }
        var file = Path.Combine(Path.GetDirectoryName(db.Data)!, "edit.sql");
        try { File.WriteAllText(file, sql.AppendLine("COMMIT;").ToString()); db.Import(file); } finally { File.Delete(file); }
    }
    public static string Digest(MySqlLab db)
    {
        var rows = db.Sql("SELECT * FROM departments ORDER BY department_id; SELECT * FROM courses ORDER BY course_id; SELECT * FROM students ORDER BY student_id; SELECT * FROM enrollments ORDER BY enrollment_id; SELECT * FROM grades ORDER BY enrollment_id;");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rows)));
    }
}