# UniDesk

UniDesk dùng chung MySQL cho hồ sơ sinh viên, bảng điểm và ba kịch bản phục hồi. Máy chủ thử nghiệm chỉ nghe trên máy cục bộ, không cần mật khẩu của dịch vụ MySQL đang cài.

## Chạy trong VS Code

Mở thư mục gốc `DMS_011968116202`. Chọn **Terminal → Run Task… → UniDesk - Mở ứng dụng quản lý sinh viên**. Bạn cũng có thể nhấp đúp `UniDesk/Mo UniDesk.cmd` trong File Explorer hoặc chạy lệnh sau từ gốc dự án.

```powershell
dotnet run --project UniDesk/UniDesk.csproj
```

Ứng dụng mở cửa sổ Chrome hoặc Edge nếu tìm thấy ở đường dẫn cài đặt mặc định. Có thể truy cập trực tiếp tại [UniDesk](http://127.0.0.1:51935/#lab). Khi đã có một phiên đang chạy, lệnh trên mở lại phiên đó. Để nạp mã mới, kết thúc kịch bản và dừng phiên cũ trước khi chạy lại. Giữ Terminal mở khi trình diễn. Nhấn **Ctrl+C** trong Terminal để tắt máy chủ.

## Yêu cầu trên Windows

- Máy chạy mã nguồn cần .NET 10 SDK. Máy chạy bản phát hành cần ASP.NET Core Runtime 10.
- Dùng MySQL Community Server 8.4 hoặc 8.0 từ 8.0.16. Bản thử đã chạy trên 8.4.13 và 8.0.46. Cần đủ `mysql.exe`, `mysqld.exe`, `mysqldump.exe` và `mysqlbinlog.exe` trong cùng thư mục. Chỉ có Workbench là chưa đủ.
- Nếu MySQL nằm ngoài thư mục mặc định hoặc PATH, đặt biến môi trường trong PowerShell trước khi chạy.

```powershell
$env:UNIDESK_MYSQL_BIN = 'D:\MySQL\mysql-8.0.46-winx64\bin'
dotnet run --project UniDesk/UniDesk.csproj
```

## Dữ liệu và trình diễn

- Khi build, dự án lấy [schema.sql](../MySQL/schema.sql), [data.sql](../MySQL/data.sql) và [check.sql](../MySQL/check.sql) từ thư mục MySQL. Khi khởi động, ứng dụng kiểm tra bộ mẫu rồi nạp các chỉnh sửa đã lưu từ `%LOCALAPPDATA%\UniDesk-MySQL\students.json`. Bộ mẫu thay đổi cần cập nhật số lượng và CRC32 trong `check.sql` tương ứng.
- **Đặt lại mẫu** có xác nhận và tạo một bản sao JSON trong trình duyệt. Xuất JSON nếu muốn chuyển hồ sơ giữa các máy. ADMIN chỉ là nhãn hiển thị. Chỉ dùng dữ liệu giả lập.
- **Rollback** hiển thị email của SV00002 trong giao dịch chưa COMMIT. Mở **Hồ sơ liên quan** rồi quay về mô phỏng để hoàn tác.
- **Full Restore** xóa 10 dòng điểm đầu tiên theo mã đăng ký. Ở bước 3 chọn **Xem bảng điểm** để thấy 190 kết quả trên bộ mẫu. Sau bước 4 kiểm tra lại đủ 200 kết quả.
- **PITR** giữ giao dịch cập nhật email hợp lệ và bỏ lần ghi sai. Để trống giờ nếu muốn dùng mốc gợi ý. Sau khi so sánh 5 bảng, ứng dụng áp dụng kết quả phục hồi vào dữ liệu đang dùng.
- **Chạy tất cả** tự động thực hiện cả ba kịch bản và tạo báo cáo tổng hợp. Tệp SQL, báo cáo và nhật ký nằm trong `KetQua` cạnh `UniDesk.dll`. Với lệnh chạy mặc định, đường dẫn là `UniDesk/bin/Debug/net10.0/KetQua`.

## Đóng gói cho máy khác

Từ thư mục gốc, chạy lệnh dưới đây rồi gửi cả thư mục `UniDesk/bin/ban-phat-hanh` cho thành viên nhóm. Dùng thư mục đầu ra mới để tránh gửi kèm dữ liệu của các lần chạy cũ.

```powershell
dotnet publish UniDesk/UniDesk.csproj -c Release --no-self-contained -o UniDesk/bin/ban-phat-hanh
```

Máy nhận giải nén vào thư mục có quyền ghi và mở `Mo UniDesk.cmd`. Bản phát hành có sẵn ba tệp SQL mẫu.
