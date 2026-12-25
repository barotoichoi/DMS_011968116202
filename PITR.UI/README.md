# UniRestore trên Windows

Giao diện Windows Forms dựa trên bản của nhóm tại commit `e829069`. Cần .NET 10 SDK và MySQL Server 8.4 hoặc 8.0.

Chạy từ thư mục gốc của dự án bằng PowerShell.

```powershell
dotnet run --project PITR.UI/PITR.UI.csproj
```

Khi build, ứng dụng tạo tệp mẫu trong thư mục đầu ra từ `MySQL/schema.sql` và `MySQL/data.sql` có sẵn trong dự án.

1. Giữ **Use a MySQL backup file** để dùng `uni_full_200.sql` với 100 sinh viên và 200 dòng điểm. **Small demo dataset** chỉ có 9 bản ghi.
2. Kiểm tra **MySQL bin folder**. Nếu cần, chọn **Find folder** và trỏ tới thư mục chứa mysql.exe, mysqld.exe, mysqldump.exe và mysqlbinlog.exe.
3. Bấm **Start recovery run**, sau đó bấm **Continue to next step** mỗi khi chương trình chờ.
4. Để trống giờ và bấm **Use this time** để chọn mốc sau lần sửa đúng và trước lần sửa sai.
5. Bấm **Continue to next step**. Khi thấy **PASS**, để trống và bấm **Send response** để kết thúc. Nếu muốn kiểm tra qua Workbench, nhập P trước khi gửi, sau đó gửi một dòng trống khi xem xong.

Chương trình chạy TV4.dll trong thư mục riêng của giao diện trên hai máy chủ MySQL tạm. Báo cáo nằm trong `PITR/KetQua`. Chỉ nạp tệp SQL từ nguồn tin cậy.
