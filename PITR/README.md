# Phục hồi theo thời điểm với MySQL và C# .NET 10

Chương trình tạo hai máy chủ MySQL tạm trên 127.0.0.1 với cổng riêng. Cả hai có database `uni`. Nguồn giữ giao dịch sai để đối chiếu. Đích phục hồi từ bản sao lưu và binary log (binlog) của nguồn. Không cần mật khẩu của dịch vụ MySQL trên máy.

## Chạy từ Terminal tại thư mục PITR

Dùng Windows, .NET 10 SDK và MySQL Community Server 8.0 (đã thử trên 8.0.46). Cần đủ `mysqld.exe`, `mysql.exe`, `mysqldump.exe`, `mysqlbinlog.exe` trong cùng thư mục. Workbench chỉ dùng để quan sát nếu muốn. Không cần cài thêm thư viện NuGet hay PostgreSQL.

| Mục đích | Lệnh |
|---|---|
| Vừa clone, chưa có file dữ liệu của nhóm | `dotnet run -- --demo --step` |
| Dùng Full Backup mới nhất của TV2, tự chọn thời điểm | `dotnet run -- --step` |
| Chạy tự động với Full Backup mới nhất của TV2 | `dotnet run` |
| Chỉ định file đầu vào | `dotnet run -- --file "C:\MySQL_Backup\uni_full_20261224_204809.sql" --step` |
| Chọn thư mục công cụ khác | `dotnet run -- --demo --bin "D:\MySQL\bin"` |

Mỗi lần chạy, PITR tìm `uni_full_yyyyMMdd_HHmmss.sql` trong `C:\MySQL_Backup` do [full_backup.ps1](../full_backup/scripts/full_backup.ps1) tạo. Chương trình xét ngày giờ trong tên file từ mới đến cũ, kiểm tra phần đầu và dòng kết thúc của mysqldump rồi in đường dẫn đã chọn. Nếu bản mới còn đang ghi hoặc rỗng, PITR báo bỏ qua và thử bản trước. Nếu tất cả bản đúng tên trong thư mục này đều không dùng được, PITR dừng để bạn kiểm tra.

Nếu thư mục trên không có file đúng tên, PITR tìm theo cùng quy tắc trong `PITR/Backup`. Khi ở đó chỉ có một file SQL đặt tên khác, PITR dùng file đó như trước. Dùng `--file` để chọn chính xác một bản hoặc `--demo` để dùng mẫu nhỏ. Hai tùy chọn này bỏ qua việc tự tìm.

Mặc định chương trình tìm công cụ ở `C:\Program Files\MySQL\MySQL Server 8.0\bin`. Dành khoảng 2 GB trống trên ổ chứa dự án để tạo hai thư mục dữ liệu thử nghiệm.

## Dữ liệu và phạm vi phục hồi

- Mẫu nhỏ có 9 dòng, gồm 2 sinh viên và 1 lượt chờ điểm. Đây là dữ liệu dùng để tập demo.
- Dữ liệu mẫu MySQL của nhóm có 5 khoa, 200 môn học, 10.000 sinh viên, 100.000 lượt đăng ký và 100.000 kết quả học tập.
- Khi nhận backup MySQL khác, dùng SQL UTF-8 tin cậy chứa cấu trúc và dữ liệu trong một database. Tài khoản nhập chỉ có quyền trên `uni`. Tránh các lệnh đặt GTID toàn cục, tạo tài khoản hay đặt DEFINER của người khác. Đối chiếu với [cấu trúc MySQL](Sql/00_Schema.sql). Cần 5 bảng InnoDB cùng tên và cột, sinh viên số 1 có email khác hai giá trị thử. Bản sao lưu dạng Custom của PostgreSQL phải chuyển đổi trước, đổi đuôi tệp không có tác dụng.
- File nhập cung cấp dữ liệu ban đầu. Chương trình tự tạo Full Backup bằng MySQL và chỉ phát lại giao dịch của **lần chạy hiện tại**. Không có lịch sử giao dịch trước lúc xuất dữ liệu của nhóm.

## Bảy bước trình bày

1. Nạp dữ liệu vào máy chủ nguồn, bật binlog dạng ROW và đọc trạng thái A bằng [01_TrangThai.sql](Sql/01_TrangThai.sql).
2. Mở file binlog mới, ghi vị trí đầu và chạy `mysqldump --single-transaction`. Xác nhận vị trí chưa đổi trong thời gian sao lưu.
3. Chạy [02_GiaoDichDung.sql](Sql/02_GiaoDichDung.sql) để lưu email `tv4ok@example.com` tại B. Trong chế độ từng bước, có thể chờ 10 giây trước khi sang bước 4 để dễ chọn mốc.
4. Chạy [03_SuCo.sql](Sql/03_SuCo.sql) để lưu nhầm email `tv4err@example.com` tại C. Cả hai giao dịch đều đã COMMIT.
5. Đóng file binlog bằng `FLUSH BINARY LOGS`. Đọc thời điểm COMMIT và vị trí kết thúc từng giao dịch bằng `mysqlbinlog --base64-output=DECODE-ROWS -vv`. Nhập giờ Việt Nam `HH:mm:ss` giữa B và C hoặc nhấn Enter để dùng mốc gợi ý. Chỉ nhập đến giây, ví dụ `20:51:35`. Nếu qua ngày, nhập `dd/MM/yyyy HH:mm:ss`. Nhập Q để dừng.
6. Nạp bản sao lưu vào đích và kiểm tra khớp A. [Binlog.cs](Binlog.cs) chọn vị trí cuối của giao dịch đã hoàn tất trước hoặc tại mốc nhập. Chạy `mysqlbinlog --start-position=... --stop-position=...` rồi chuyển kết quả cho `mysql` ở đích. Bản DECODE-ROWS chỉ dùng để đọc. Không cập nhật lại email bằng tay.
7. Đối chiếu email, SHA-256 toàn bảng students theo student_id, số dòng của từng bảng, lượt chờ điểm và tham chiếu lỗi. PASS yêu cầu đích D khớp B và nguồn vẫn giữ C. Đây là kiểm thử có đúng hai giao dịch trong cùng một file binlog. Nếu gặp thêm giao dịch hay đổi file giữa chừng, chương trình dừng để tránh chọn sai mốc.

## Kiểm tra bằng MySQL Workbench

Ở cuối bước 7 với `--step`, nhập P rồi Enter. Giữ cửa sổ Terminal mở. Tạo hai kết nối Standard TCP/IP tới `127.0.0.1`, tài khoản `tv4_view`, schema `uni`. Dùng đúng cổng và mật khẩu tạm riêng của nguồn và đích trên màn hình. Không lưu hoặc chụp mật khẩu. Chạy [04_XemTrongWorkbench.sql](Sql/04_XemTrongWorkbench.sql) trên cả hai. Email ở nguồn phải là `tv4err@example.com`, ở đích là `tv4ok@example.com`. Đóng kết nối rồi nhấn Enter trong Terminal để dừng cả hai máy chủ.

## Minh chứng

Mỗi lần chạy có thư mục `KetQua/<lần chạy>/` riêng với báo cáo `bao-cao.html`, nhật ký `minh-chung.txt`, tọa độ `binlog.txt` và các log của máy chủ. Chỉ dùng `--keep` nếu muốn giữ thêm `base.sql`, file binlog và `replay.sql` để xem lại. Các file này có thể chứa thông tin sinh viên. Không đưa chúng lên Git. Dùng Enter hoặc Q ở màn hình chọn giờ để chương trình dọn dữ liệu tạm.

Tham khảo [MySQL 8.0 – phục hồi theo vị trí sự kiện binlog](https://dev.mysql.com/doc/refman/8.0/en/point-in-time-recovery-positions.html).
