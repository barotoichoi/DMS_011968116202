using System.Net;
using System.Globalization;

static class Report
{
    public static void Write(string root, string version, bool ok, string file, string hash, long size, long ms,
        string target, List<Commit> commits, string range, Snapshot[] states)
    {
        string H(string value) => WebUtility.HtmlEncode(value);
        string N(long value) => value.ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
        string Row(string name, Func<Snapshot,long> get) =>
            $"<tr><th>{name}</th>" + string.Concat(states.Select(s=>$"<td>{N(get(s))}</td>"))+"</tr>";
        string[] labels = ["A · Ban đầu","B · Trước sự cố","C · Sau sự cố","D · Sau phục hồi"];
        string emails = string.Concat(states.Select((s,i)=>$"<div><b>{labels[i]}</b><br>{H(s.Email)}</div>"));
        string conclusion = ok
            ? "Bản phục hồi giữ email hợp lệ ở B. Nguồn vẫn giữ email sai ở C. Mã SHA-256 của bảng students, số dòng từng bảng, số lượt chờ điểm và số tham chiếu lỗi ở D đều khớp B."
            : "Các phép kiểm tra chưa đạt. Xem nhật ký trước khi sử dụng kết quả.";
        string source = hash switch {
            "" => "Dữ liệu mẫu nhỏ, chỉ dùng để tập demo.",
            "52524C840BBFAB3D9B0794262F9336A904AC310150B134DB4F6C0099138649DE" =>
                "Dữ liệu từ bản sao lưu của TV2 đã được chuyển sang MySQL. Các giao dịch và binlog được tạo trên máy chủ MySQL thử nghiệm.",
            _ => "Dữ liệu được nhập từ tệp SQL của MySQL."
        };
        File.WriteAllText(Path.Combine(root,"bao-cao.html"), $$"""
        <!doctype html><html lang="vi"><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1">
        <title>MySQL PITR · {{H(file)}}</title>
        <style>
        *{box-sizing:border-box}body{margin:0;background:#edf2f5;color:#19354a;font:16px/1.5 "Segoe UI",Arial,sans-serif}
        main{max-width:1040px;margin:24px auto;background:white;padding:32px;border-radius:16px}
        header{border-top:5px solid #087569;padding-top:15px}h1{margin:5px 0;font-size:28px}h2{font-size:19px;margin:18px 0 8px}
        em{float:right;font:700 20px Arial;padding:7px 12px;border:2px solid;border-radius:6px;color:{{(ok?"#086952":"#ae3019")}}}
        p{margin:6px 0}small{color:#456077}code{overflow-wrap:anywhere;font-family:Consolas,monospace}
        section{display:grid;grid-template-columns:repeat(4,1fr);gap:7px;margin:10px 0}section div{background:#eff4fa;border-radius:7px;padding:10px;font-size:15px;overflow-wrap:anywhere}
        section div:nth-child(2),section div:last-child{background:#e0f5ee;color:#125744}section div:nth-child(3){background:#fff0e7;color:#913b16}
        table{width:100%;border-collapse:collapse;text-align:right}th,td{padding:5px 9px;border-bottom:1px solid #d6e0e4}th:first-child{text-align:left}
        thead,tr:last-child{background:#edf4f6}aside{padding:12px 16px;background:#f1f7fa;border-left:4px solid #32708c;margin:12px 0}a{color:#155675}
        @media(max-width:750px){main{padding:12px}section{grid-template-columns:1fr 1fr}table{font-size:12px}th,td{padding:4px 2px} }
        @media print{main{margin:0;padding:0}body{font-size:10pt;background:white}footer{display:none}section div{font-size:10pt} }
        </style>
        <main><header><em>{{(ok?"PASS":"FAIL")}}</em><small>MySQL {{H(version)}} &nbsp; / &nbsp; C# .NET 10</small>
        <h1>Phục hồi dữ liệu theo thời điểm</h1>
        <b>{{H(file)}}</b> · {{source}}</header>
        <p>Bản sao lưu MySQL do mysqldump tạo tại A · {{N(size)}} byte · {{N(ms)}} ms</p>
        <h2>Đối chiếu email của sinh viên có mã số 1</h2><section>{{emails}}</section>
        <p>Mốc phục hồi <b>{{RecoveryTime.Display(target)}} (UTC+7)</b></p>
        <small>COMMIT đúng lúc {{RecoveryTime.Display(commits[0].Utc)}} · COMMIT sai lúc {{RecoveryTime.Display(commits[1].Utc)}} (giờ Việt Nam)</small>
        <p><code>mysqlbinlog {{H(range)}}</code></p>
        <h2>Kiểm tra dữ liệu trong cơ sở dữ liệu uni</h2>
        <table><thead><tr><th>Chỉ số</th><th>A</th><th>B</th><th>C</th><th>D</th></tr></thead><tbody>
        {{Row("departments",x=>x.Departments)}}{{Row("courses",x=>x.Courses)}}{{Row("students",x=>x.Students)}}
        {{Row("enrollments",x=>x.Enrollments)}}{{Row("grades",x=>x.Grades)}}
        {{Row("Chờ điểm",x=>x.Pending)}}{{Row("Tham chiếu lỗi",x=>x.Invalid)}}{{Row("Tổng 5 bảng",x=>x.Total)}}
        </tbody></table>
        <aside><b>Kiểm thử phục hồi dữ liệu theo thời điểm (PITR)</b>
        <p>Sau khi nạp bản sao lưu và kiểm tra trạng thái A, MySQL đã phát lại các giao dịch đến vị trí {{commits[0].End}} trong nhật ký nhị phân. {{conclusion}}</p></aside>
        <small>SHA-256 bảng students ở D · <code>{{states[3].Digest}}</code><br>
        {{(hash.Length==0?"":"SHA-256 tệp đầu vào · <code>"+hash+"</code>")}}</small>
        <footer><a href="minh-chung.txt">Minh chứng</a> · <a href="binlog.txt">Vị trí binlog</a> · <a href="source.log">Log nguồn</a> · <a href="restored.log">Log phục hồi</a></footer>
        </main></html>
        """);
    }
}
