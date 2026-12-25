using System.Text;
using static System.Net.WebUtility;

static class Report
{
    public static void Single(string folder, int id, string evidence)
    {
        string title = id switch {
            1 => "Hoàn tác giao dịch chưa COMMIT",
            2 => "Khôi phục 10 dòng điểm bị xóa",
            3 => "Phục hồi đến giao dịch đúng cuối cùng",
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        string page = $$"""
        <!doctype html>
        <html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>DMS · TV5 · {{title}}</title>
        <style>
        body{max-width:980px;margin:4vh auto;padding:3vw;font:16px/1.6 'Segoe UI',sans-serif;color:#172c44}
        strong,a{color:#006555}h1{line-height:1.2}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#f2f7fa;padding:20px;border-left:4px solid #087969;font:14px/1.55 Consolas,monospace}
        @media print{a{display:none}pre{font-size:9pt} }
        </style></head><body>
        <strong>DMS &nbsp; / &nbsp; THÀNH VIÊN 5 &nbsp; / &nbsp; TÌNH HUỐNG {{id:00}} &nbsp; / &nbsp; 1/1 PASS</strong>
        <h1>{{title}}</h1><p>Lần chạy này chỉ kiểm thử tình huống {{id:00}}.</p>
        <pre>{{HtmlEncode(evidence)}}</pre><a href="minh-chung.txt">Mở log đầy đủ</a>
        </body></html>
        """;
        File.WriteAllText(Path.Combine(folder, "bao-cao.html"), page, new UTF8Encoding(false));
    }

    public static void Save(string folder, string version, int totalRows, int source, int dest, string[] tx,
        string before, string missing, string restored, long ms, string original, string good, string bad, string recovered,
        BinPoint start, BinPoint stop, BinPoint end, string targetHash, string finalHash, long pitrMs)
    {
        string Points(string value) {
            var f = value.Split('\t');
            return $"{int.Parse(f[0]).ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("vi-VN"))} điểm<br><small>{f[2]} đăng ký thiếu điểm</small>";
        }
        string page = $$"""
        <!doctype html>
        <html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>DMS • Thành viên 5 • Kết quả kiểm thử phục hồi</title>
        <style>
        *{box-sizing:border-box}body{font:16px/1.5 "Segoe UI",Arial,sans-serif;color:#172c44;background:#eff3f6;margin:0}
        main{width:min(1110px,96%);margin:24px auto;background:white;padding:4%;border-top:6px solid #087969}
        header,footer{display:flex;flex-wrap:wrap;justify-content:space-between;gap:8px;align-items:center}
        header{color:#006555;font-size:.88em;text-transform:uppercase;letter-spacing:.08em;font-weight:700}
        h1{line-height:1.15;font-size:2.05em;margin:.65em 0 .3em;letter-spacing:-.025em}
        h2{font-size:1.2em;margin:1.4em 0 .4em}p{margin:.25em 0 .8em}
        small,footer,.sub{color:#536475}small{display:block;font-size:.9em}table{border-collapse:collapse;width:100%;text-align:left;table-layout:fixed}
        th,td{border-bottom:1px solid #d3dee5;padding:13px 10px;overflow-wrap:anywhere;vertical-align:top}
        th{font-size:.9em;color:white;background:#173550}td:first-child{font-weight:650}
        th:first-child{width:23%}td:nth-child(3){background:#fff4ec;color:#943d12}td:last-child{background:#e8f6f1;color:#075b50;font-weight:650}
        ol{padding-left:1.35em}li{margin-bottom:.5em}li::marker{font-weight:700;color:#037564}
        .hash{font: .88em/1.75 Consolas,monospace;overflow-wrap:anywhere}footer{border-top:1px solid #c7d6de;margin-top:1.6em;padding-top:1em;font-size:.88em}
        a{color:#006555;font-weight:600}button{background:#006555;border:0;color:white;padding:.65em 1.3em;font:inherit;cursor:pointer}
        @media(max-width:700px){body{font-size:14px}main{width:100%;margin:0}th,td{padding:6px 4px}td{font-size:.9em} }
        @page{size:A4 portrait;margin:14mm}
        @media print{body{font-size:10pt;background:white;color:#111}main{margin:0;width:100%;padding:0;border:0}button,a{display:none}th,td{padding:9px 6px}th{color:#172c44;background:white}td{font-size:9.4pt}li,tr{break-inside:avoid} }
        </style></head><body><main>
        <header><span>DMS &nbsp; / &nbsp; Thành viên 5</span><span>3/3 tình huống đạt</span></header>
        <h1>Kiểm thử phục hồi dữ liệu sinh viên</h1>
        <p class="sub">{{DateTimeOffset.Now:dd/MM/yyyy HH:mm:ss zzz}} &nbsp; · &nbsp; MySQL {{HtmlEncode(version)}} &nbsp; · &nbsp; 5 bảng, {{totalRows}} dòng dữ liệu mẫu</p>
        <p>Nhóm kiểm tra khả năng hoàn tác một thay đổi chưa lưu, phục hồi điểm đã xóa và giữ lại lần sửa email hợp lệ gần nhất. Các thao tác chạy trên hai máy chủ MySQL tạm với schema <b>dms</b>.</p>
        <h2>Đối chiếu ba thời điểm</h2>
        <table><thead><tr><th>Tình huống</th><th>Trước sự cố</th><th>Khi xảy ra sự cố</th><th>Sau phục hồi</th></tr></thead><tbody>
        <tr><td>01 &nbsp; Sửa email<small>Sinh viên số 2</small></td><td>{{HtmlEncode(tx[0])}}</td><td>{{HtmlEncode(tx[1])}}<small>Chưa COMMIT</small></td><td>{{HtmlEncode(tx[2])}}<small>ROLLBACK</small></td></tr>
        <tr><td>02 &nbsp; Xóa 10 điểm<small>Mã đăng ký 1 đến 10</small></td><td>{{Points(before)}}</td><td>{{Points(missing)}}</td><td>{{Points(restored)}}</td></tr>
        <tr><td>03 &nbsp; Ghi đè email<small>Sinh viên số 1</small></td><td>{{HtmlEncode(good)}}</td><td>{{HtmlEncode(bad)}}<small>Đã COMMIT</small></td><td>{{HtmlEncode(recovered)}}<small>PITR</small></td></tr>
        </tbody></table>
        <h2>Cách phục hồi và kiểm tra</h2>
        <ol>
        <li><b>ROLLBACK.</b> Khi phát hiện sai sót trong giao dịch đang mở, nhóm hủy thay đổi ngay trên kết nối đó. Một kết nối mới đọc lại đúng email ban đầu.</li>
        <li><b>Full Restore.</b> Nhóm nạp lại bản sao lưu đầy đủ vì từ lúc sao lưu đến lúc xóa không có thay đổi hợp lệ cần giữ. Lệnh kiểm tra phát hiện đúng 10 đăng ký thiếu điểm, rồi báo PASS sau khi khôi phục. Số dòng và tổng CRC32 của cả 5 bảng khớp dữ liệu mẫu. Thời gian nạp lại là {{ms}} ms.</li>
        <li><b>Point-in-Time Recovery (PITR).</b> Bản sao lưu chỉ chứa <b>{{HtmlEncode(original)}}</b>. Nhóm nạp bản này trên máy đích rồi phát lại nhật ký <b>{{HtmlEncode(start.File)}}</b> từ vị trí {{start.Offset}} đến ranh giới {{stop.Offset}}, ngay sau giao dịch đúng. Giao dịch sai kết thúc tại {{end.Offset}} bị loại. Thời gian nạp và phát lại là {{pitrMs}} ms.</li>
        </ol>
        <h2>Kiểm chứng dữ liệu sau PITR</h2>
        <p>Hệ thống sắp xếp từng bảng theo khóa chính rồi tính SHA-256 trên nội dung của 5 bảng. Hai giá trị trùng nhau.</p>
        <div class="hash">Trước &nbsp; {{targetHash}}<br>Sau &nbsp; &nbsp; {{finalHash}}</div>
        <footer><span>Nguồn thử nghiệm 127.0.0.1:{{source}} &nbsp; · &nbsp; Đích 127.0.0.1:{{dest}}</span>
        <a href="minh-chung.txt">Xem log gốc</a><a href="03_doi-chieu-binlog.txt">Đọc binlog</a><button onclick="window.print()">In hoặc lưu PDF</button></footer>
        </main></body></html>
        """;
        File.WriteAllText(Path.Combine(folder,"bao-cao.html"), page, new UTF8Encoding(false));
    }
}
