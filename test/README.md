# Thành viên 5 · Mô phỏng sự cố và kiểm thử phục hồi trên MySQL

## Chạy trong VS Code

1. Trong **File → Open Folder**, chọn thư mục gốc **DMS_011968116202** chứa cả `.vscode`, `MySQL` và `test`.
2. Nhấn **Ctrl + Shift + B** để chạy cả ba tình huống theo từng bước. Nếu có danh sách, chọn **TV5 - Chạy 3 sự cố từng bước**.
3. Trong Terminal, đợi **PASS 01**, chụp ba dòng **TRƯỚC / SỰ CỐ / SAU**, rồi nhấn **Enter**. Làm tương tự sau **PASS 02**. Đợi dòng **3/3 PASS** và đường dẫn báo cáo. Mỗi lần dừng là sau khi một tình huống đã phục hồi xong.
4. Để chạy riêng, chọn **Terminal → Run Task… → TV5 - Chọn một sự cố** rồi chọn **01**, **02** hoặc **03**. Mỗi lần chạy riêng dùng dữ liệu mẫu mới và cho kết quả **1/1 PASS** nếu đạt.
5. Để chạy liền mạch, chọn **Terminal → Run Task… → TV5 - Chạy tự động cả 3 sự cố**.

Các tác vụ gọi lệnh `dotnet` trong Terminal. Máy cần Windows, .NET SDK hỗ trợ `net10.0`, .NET Runtime 10 và MySQL Server. Chương trình tìm trong `C:\Program Files\MySQL`, ưu tiên `MySQL Server 8.4\bin` rồi đến `MySQL Server 8.0\bin`. Thư mục được chọn phải có đủ `mysql.exe`, `mysqld.exe`, `mysqldump.exe` và `mysqlbinlog.exe`. Không cần cài tiện ích C# để chạy các tác vụ này.

## Các lệnh tương đương trong Terminal

Mở Terminal tại thư mục gốc DMS, chọn **một** lệnh phù hợp.

| Mục đích | Lệnh |
|---|---|
| Cả ba tình huống, dừng để chụp ảnh | `dotnet run --project test/TV5.csproj -- --step` |
| Cả ba tự động | `dotnet run --project test/TV5.csproj` |
| Sửa email chưa COMMIT | `dotnet run --project test/TV5.csproj -- --case 1` |
| Xóa 10 dòng điểm | `dotnet run --project test/TV5.csproj -- --case 2` |
| Khôi phục đến trước lần sửa sai | `dotnet run --project test/TV5.csproj -- --case 3` |

## Đọc mã và giải thích kết quả

Mở [Program.cs](Program.cs) rồi dùng **Ctrl + F** tìm một trong ba hàm dưới đây.

| Hàm | Sự cố và cách kiểm chứng |
|---|---|
| `Rollback()` | Sinh viên 2 bị sửa nhầm email trong một giao dịch đang mở. Đọc email ở ba thời điểm trong cùng kết nối. Sau `ROLLBACK`, một kết nối mới cũng đọc được email gốc. |
| `FullRestore()` | Xóa điểm của mã đăng ký 1–10 rồi COMMIT. Số dòng giảm từ 200 xuống 190 và `check.sql` báo FAIL do thiếu 10 điểm. Sau khi nạp lại bản sao, 10 dòng trở lại và kiểm tra phải PASS. Không có giao dịch hợp lệ khác cần giữ sau mốc sao lưu này. |
| `Pitr()` | Sau khi sao lưu, cập nhật email đúng rồi cập nhật sai, cả hai đều COMMIT. Máy đích nạp bản sao và phát lại binlog tới cuối giao dịch đúng. SHA-256 của nội dung 5 bảng trên máy đích phải khớp thời điểm ngay trước sự cố. |

[MySqlLab.cs](MySqlLab.cs) khởi tạo MySQL trên cổng cục bộ riêng, kiểm tra đường dẫn dữ liệu và mã máy chủ trước khi mô phỏng. Dữ liệu nguồn nằm ở [MySQL](../MySQL). Chương trình đổi chỉ thị chọn schema sang `dms` trong bản nạp tạm và giữ nguyên email mẫu. Máy chủ cổng 3306 không tham gia. Để chương trình chạy đến khi Terminal báo kết thúc để các tiến trình tạm được dọn dẹp.

## Nơi lưu kết quả

Mở **test → KetQua → thư mục của lần chạy** trong Explorer của VS Code. Tên mỗi thư mục gồm ngày, giờ và một mã ngắn. Đường dẫn chính xác hiện ở Terminal.

- `minh-chung.txt` ghi giá trị trước, khi xảy ra sự cố và sau phục hồi.
- `bao-cao.html` do [Report.cs](Report.cs) tạo khi kiểm thử thành công. Nhấp phải → **Reveal in File Explorer** rồi mở bằng trình duyệt.
- Khi chạy PITR, `03_doi-chieu-binlog.txt` cho phép kiểm tra cả hai giao dịch. Tệp `03_phat-lai.sql` chỉ gồm đoạn cần phát lại.
- Tệp sao lưu và phục hồi chỉ dùng cho môi trường thử nghiệm. Tránh nạp chúng vào máy chủ chính.

Git bỏ qua `test/bin`, `test/obj` và `test/KetQua`. Để nộp minh chứng, lấy báo cáo và log của cùng một lần chạy. Nếu có dòng **CHƯA HOÀN TẤT**, xem phần cuối log của lần đó để tìm nguyên nhân.
