using System.Net;
using System.Globalization;

static class Report
{
    public static void Write(string root, string version, bool ok, string file, string hash, long bytes, long importMs,
        long baseSize, long baseMs, string segment, string valid, string target, string before, string after, params Snapshot[] s)
    {
        string H(string v) => WebUtility.HtmlEncode(v);
        string N(long n) => n.ToString("N0",CultureInfo.GetCultureInfo("vi-VN"));
        string Local(string t) => DateTimeOffset.ParseExact(t,"yyyy-MM-dd HH:mm:ss.ffffffzz",CultureInfo.InvariantCulture)
            .ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm:ss.ffffff");
        string Row(string name,Func<Snapshot,long> value) => $"<tr><th>{name}</th>" +
            string.Concat(s.Select(p=>$"<td>{N(value(p))}</td>"))+"</tr>";
        string[] labels=["A · Dữ liệu ban đầu","B · Mốc cần giữ","C · Sau sự cố","D · Đã khôi phục"];
        var emails = string.Concat(s.Select((p,i)=>$"<div><b>{labels[i]}</b><br>{H(p.Email)}</div>"));
        var summary = ok
            ? $"Sau khi nhập dữ liệu vào một cụm PostgreSQL riêng, nhóm đã tạo và kiểm tra bản sao lưu vật lý. Nhóm cập nhật đúng email của sinh viên có mã số 1 (mốc B), sau đó cố ý ghi đè bằng email sai (mốc C). PostgreSQL dùng bản sao lưu và nhật ký giao dịch (WAL) để phục hồi dữ liệu về thời điểm {Local(target)} (giờ Việt Nam), ngay trước khi xảy ra lỗi. Bản phục hồi (mốc D) có email đúng, còn bản nguồn vẫn giữ email sai. Mã băm của bảng students, số dòng của từng bảng trong 5 bảng và kết quả kiểm tra tính toàn vẹn ở mốc D đều khớp với mốc B."
            : "Kết quả kiểm tra chưa đạt. Hãy xem nhật ký của cụm nguồn và cụm phục hồi trước khi đưa kết quả này vào báo cáo.";
        var sample = file.StartsWith("MO_PHONG_") ? "<aside><b>DỮ LIỆU MÔ PHỎNG</b> · Kết quả kiểm thử bằng file tự tạo, chưa sử dụng bản sao lưu thật của nhóm.</aside>" : "";
        File.WriteAllText(Path.Combine(root,"bao-cao.html"),$$"""
        <!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>PITR · {{H(file)}}</title>
        <style>
        *{box-sizing:border-box}body{margin:0;background:#edf2f5;color:#17364a;font:16px/1.5 "Segoe UI",Arial,sans-serif}
        main{max-width:1040px;margin:24px auto;background:white;padding:32px;border-radius:16px}
        header{border-top:5px solid #087569;padding-top:15px}h1{margin:5px 0;font-size:29px}h2{font-size:19px;margin:18px 0 8px}
        em{float:right;font:700 20px Arial;padding:7px 12px;border:2px solid;border-radius:6px;color:{{(ok?"#086952":"#ae3019")}}}
        p{margin:6px 0}small{color:#456077}code{overflow-wrap:anywhere;font-family:Consolas,monospace}
        section{display:grid;grid-template-columns:repeat(4,1fr);gap:7px;margin:10px 0}section div{background:#eff4fa;border-radius:7px;padding:10px;font-size:15px;overflow-wrap:anywhere}
        section div:nth-child(2),section div:last-child{background:#e0f5ee;color:#125744}section div:nth-child(3){background:#fff0e7;color:#913b16}
        table{width:100%;border-collapse:collapse;text-align:right}th,td{padding:5px 9px;border-bottom:1px solid #d6e0e4}th:first-child{text-align:left}
        thead,tr:last-child{background:#edf4f6}aside{padding:12px 16px;background:#f1f7fa;border-left:4px solid #32708c;margin:12px 0}a{color:#155675}
        @media(max-width:750px){main{padding:12px}section{grid-template-columns:1fr 1fr}table{font-size:12px}td,th{padding:4px 2px} }
        @media print{main{margin:0;padding:0}body{font-size:10pt;background:white}h2{margin:12px 0 6px;font-size:13pt}th,td{padding:3px}section div{font-size:10pt}footer{display:none} }
        </style>
        <main><header><em>{{(ok?"PASS":"FAIL")}}</em><small>{{H(version)}} &nbsp; / &nbsp; C# .NET 10</small>
        <h1>Phục hồi email sinh viên theo thời điểm</h1>
        Tệp đầu vào <b>{{H(file)}}</b> · {{N(bytes)}} byte · pg_restore {{N(importMs)}} ms</header>
        {{sample}}
        <h2>Thay đổi của student_id = 1</h2><section>{{emails}}</section>
        <p>Mốc phục hồi tại Việt Nam <b>{{Local(target)}} (UTC+7)</b></p>
        <p><code>recovery_target_time = '{{target}}'</code></p>
        <small>Máy chủ ghi nhận sau giao dịch đúng lúc {{valid}}, trước lệnh sai lúc {{before}} và sau COMMIT sai lúc {{after}}.</small>
        <h2>Đối chiếu dữ liệu của uni_tv4</h2>
        <table><thead><tr><th>Chỉ số</th><th>A</th><th>B</th><th>C</th><th>D</th></tr></thead><tbody>
        {{Row("departments",x=>x.Departments)}}{{Row("courses",x=>x.Courses)}}{{Row("students",x=>x.Students)}}
        {{Row("enrollments",x=>x.Enrollments)}}{{Row("grades",x=>x.Grades)}}{{Row("Chờ điểm",x=>x.Pending)}}
        {{Row("Tham chiếu lỗi",x=>x.Invalid)}}{{Row("Tổng 5 bảng",x=>x.Total)}}
        </tbody></table>
        <p>{{(s[0].MatchesReadme?"Số liệu đầu vào khớp README của TV2.":"Lưu ý số liệu đầu vào khác README của TV2.")}}</p>
        <p>Dấu kiểm tra toàn bảng students tại B và D <b>{{(s[1].Digest==s[3].Digest?"trùng khớp":"khác nhau")}}</b> · <code>{{H(s[3].Digest)}}</code></p>
        <p>Base backup {{N(baseSize)}} byte · Tạo và xác minh {{N(baseMs)}} ms · WAL <code>{{H(segment)}}</code></p>
        <aside lang="vi"><b>Kiểm thử phục hồi dữ liệu theo thời điểm (PITR)</b><p>{{summary}}</p></aside>
        <small>SHA-256 của tệp đầu vào &nbsp; <code>{{hash}}</code></small>
        <footer><a href="minh-chung.txt">Console</a> · <a href="recovery.conf.txt">Cấu hình</a> · <a href="source.log">Log nguồn</a> · <a href="restored.log">Log phục hồi</a></footer>
        </main></html>
        """);
    }
}
