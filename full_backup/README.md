# FULL BACKUP VÀ KIỂM TRA TÍNH TOÀN VẸN

## 1. Giới thiệu

Tài liệu trình bày quá trình thực hiện nhiệm vụ trong đề tài **Simulate the Backup and Recovery of Database**, sử dụng hệ quản trị cơ sở dữ liệu MySQL.

Các công việc chính:

- Thực hiện Full Backup cho database `uni`.
- Kiểm tra file backup sau khi tạo.
- Khôi phục dữ liệu vào database thử nghiệm.
- So sánh dữ liệu giữa database gốc và database sau Restore.
- Kiểm tra cấu trúc và tính toàn vẹn dữ liệu.
- Mô phỏng thay đổi dữ liệu và khôi phục lại từ bản backup.
- Lưu lại script, log và hình ảnh minh chứng để phục vụ kiểm tra và tái hiện quy trình.

## 2. Môi trường thực hiện

| Thành phần | Thông tin |
|---|---|
| Hệ điều hành | Windows 11 |
| MySQL Server | 8.0.46 |
| Công cụ quản lý | MySQL Workbench |
| Host | localhost |
| Port | 3306 |
| Tài khoản | root@localhost |
| Database gốc | `uni` |
| Database thử nghiệm | `uni_restore_test` |
| Định dạng backup | SQL |

Đường dẫn công cụ:

- `mysqldump.exe`: `C:\Program Files\MySQL\MySQL Server 8.0\bin\mysqldump.exe`
- `mysql.exe`: `C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe`

## 3. Cấu trúc thư mục

```text
full_backup/
│
├── README.md
├── verification.sql
│
├── scripts/
│   ├── full_backup.ps1
│   └── restore_test.ps1
│
├── evidence/
│   ├── 01_mysql_environment.jpg
│   ├── 02_database_structure.webp
│   ├── 03_data_record_counts.jpg
│   ├── 04_data_integrity_check.jpg
│   ├── 05_backup_tool_and_directory.jpg
│   ├── 06_mysql_connection_info.jpg
│   ├── 07_full_backup_script.jpg
│   ├── 08_backup_execution.jpg
│   ├── 09_backup_file_validation.jpg
│   ├── 10_restore_file_preparation.jpg
│   ├── 11_restore_process.jpg
│   ├── 12_restored_structure.jpg
│   ├── 13_data_comparison.jpg
│   ├── 14_integrity_verification.jpg
│   ├── 15_update_test.jpg
│   ├── 16_restore_verification.jpg
│   └── 17_final_data_verification.jpg
│
└── logs/
    ├── full_backup.log
    ├── backup_error.log
    └── keep.txt
```

## 4. Kiểm tra database ban đầu

Database `uni` được chuẩn bị từ các file SQL của Thành viên 1.

Database gồm 5 bảng và 1 view:

- `departments`
- `students`
- `courses`
- `enrollments`
- `grades`
- `bang_diem` (view)

### 4.1. Số lượng bản ghi ban đầu

| Bảng | Số lượng bản ghi |
|---|---:|
| departments | 5 |
| courses | 200 |
| students | 10,000 |
| enrollments | 100,000 |
| grades | 100,000 |
| **Tổng cộng** | **210,205** |

### 4.2. Kiểm tra tính toàn vẹn ban đầu

Sử dụng `check.sql` của Thành viên 1 để kiểm tra dữ liệu trước khi thực hiện backup.

Kết quả: `PASS`.

Dữ liệu tiếng Việt được hiển thị chính xác.

## 5. Thực hiện Full Backup

### 5.1. Công cụ thực hiện

Sử dụng `mysqldump.exe` để sao lưu database `uni`.

Script thực hiện:

`full_backup/scripts/full_backup.ps1`

Các tùy chọn chính:

| Tùy chọn | Chức năng |
|---|---|
| `--single-transaction` | Tạo bản sao lưu nhất quán đối với bảng sử dụng InnoDB |
| `--routines` | Sao lưu stored procedures và functions |
| `--triggers` | Sao lưu triggers |
| `--events` | Sao lưu events |
| `--hex-blob` | Hỗ trợ dữ liệu binary |
| `--default-character-set=utf8mb4` | Sử dụng bộ mã ký tự UTF-8 |
| `--set-gtid-purged=OFF` | Không ghi thông tin GTID vào file backup |
| `--databases uni` | Sao lưu database `uni` |

Script thực hiện các bước:

1. Kiểm tra sự tồn tại của `mysqldump.exe`.
2. Tạo thư mục lưu backup nếu chưa tồn tại.
3. Tạo tên file backup có kèm thời gian.
4. Thực hiện Full Backup.
5. Kiểm tra mã thoát của lệnh backup.
6. Kiểm tra file backup có tồn tại và không rỗng.
7. Tính mã SHA256.
8. Ghi kết quả vào `full_backup.log`.

### 5.2. Thông tin bản backup thực tế

| Nội dung | Kết quả |
|---|---|
| Database | `uni` |
| File backup | `uni_full_20261224_181858.sql` |
| Đường dẫn | `C:\MySQL_Backup\uni_full_20261224_181858.sql` |
| Kích thước | 4,488,320 bytes |
| Dung lượng xấp xỉ | 4.28 MB |
| Thời gian backup | 13.1706993 seconds |
| SHA256 | `1B6BF0825CA4644FAC66359B626F3D12D999523B25A5AA1C02D54084965EA1EE` |
| Status | `SUCCESS` |

File backup được tạo thành công và đã được kiểm tra.

### 5.3. Log backup

Kết quả thực hiện được lưu tại:

`logs/full_backup.log`

File lỗi:

`logs/backup_error.log`

File `backup_error.log` có dung lượng 0 bytes trong lần thực hiện thành công, không có nội dung lỗi được ghi nhận.

## 6. Chuẩn bị Restore

Để không ghi đè lên database gốc, quá trình kiểm tra khôi phục được thực hiện trên database riêng.

File sử dụng:

`C:\MySQL_Backup\uni_restore_test.sql`

File này được tạo từ bản backup gốc bằng cách thay đổi các câu lệnh tạo và lựa chọn database từ `uni` sang `uni_restore_test`.

Kết quả kiểm tra:

- File Restore đã được tạo.
- Các câu lệnh tạo và lựa chọn database trỏ đến `uni_restore_test`.
- File được lưu bằng UTF-8.

## 7. Thực hiện Restore

Sử dụng `mysql.exe` để khôi phục dữ liệu từ file `uni_restore_test.sql` vào database `uni_restore_test`.

Kết quả thực hiện Restore thực tế:

- Restore exit code: `0`.
- Database `uni_restore_test` được khôi phục thành công.
- Có đầy đủ 5 bảng và 1 view.

Database gốc `uni` không bị ghi đè trong quá trình thử nghiệm.

### 7.1. Script Restore

Script hỗ trợ tái hiện quy trình Restore:

`scripts/restore_test.ps1`

Chức năng:

- Kiểm tra sự tồn tại của `mysql.exe`.
- Kiểm tra file Restore.
- Thực hiện Restore vào database thử nghiệm.
- Kiểm tra mã thoát.
- Ghi kết quả vào `restore_test.log`.
- Ghi lỗi vào `restore_error.log`.

Lưu ý: Script đã được tạo nhưng chưa chạy thử độc lập. Kết quả Restore exit code `0` ở trên là kết quả của lần Restore thực tế được thực hiện bằng lệnh PowerShell riêng.

## 8. Kiểm tra dữ liệu sau Restore

### 8.1. So sánh số lượng bản ghi

Tiến hành so sánh số lượng bản ghi giữa database gốc `uni` và database `uni_restore_test`.

| Bảng | Database `uni` | Database `uni_restore_test` |
|---|---:|---:|
| departments | 5 | 5 |
| courses | 200 | 200 |
| students | 10,000 | 10,000 |
| enrollments | 100,000 | 100,000 |
| grades | 100,000 | 100,000 |

Kết quả: Số lượng bản ghi của các bảng đều trùng khớp.

### 8.2. Kiểm tra cấu trúc và tính toàn vẹn

Đã thực hiện:

- Kiểm tra sự tồn tại của các bảng sau Restore.
- Kiểm tra view `bang_diem`.
- Sử dụng `CHECK TABLE` để kiểm tra các bảng và view.
- Truy vấn dữ liệu từ view để xác nhận dữ liệu có thể đọc được.

Kết quả: `OK`.

Dữ liệu tiếng Việt sau khi khôi phục được hiển thị chính xác.

## 9. Mô phỏng thay đổi dữ liệu và khôi phục

### 9.1. Kiểm tra dữ liệu ban đầu

Trong database `uni_restore_test`, sinh viên có:

- `student_id`: `1`
- `full_name`: `Lê Như Hạnh`
- Email ban đầu: `sv00001@uni.example`

### 9.2. Thực hiện UPDATE

Tiến hành thay đổi email của sinh viên có `student_id = 1` thành:

`milestone_test@example.com`

Sau khi UPDATE, truy vấn xác nhận email đã được thay đổi thành công.

### 9.3. Khôi phục từ bản Full Backup

Thực hiện Restore lại từ file:

`uni_restore_test.sql`

Kết quả:

- Restore exit code: `0`.
- Email được khôi phục về `sv00001@uni.example`.
- Database gốc `uni` vẫn giữ nguyên email ban đầu.

### 9.4. Kiểm tra cuối cùng

| Nội dung | Kết quả |
|---|---|
| Email trong database gốc `uni` | `sv00001@uni.example` |
| Email trong database `uni_restore_test` | `sv00001@uni.example` |
| Số lượng bản ghi | Khớp với dữ liệu ban đầu |
| Trạng thái Restore | Thành công |

Kết quả chứng minh dữ liệu trong database thử nghiệm đã được khôi phục về trạng thái tại thời điểm tạo bản Full Backup.

## 10. File kiểm tra dữ liệu

File:

`verification.sql`

File này chứa các câu lệnh SQL phục vụ việc kiểm tra:

1. Sự tồn tại của database `uni` và `uni_restore_test`.
2. So sánh số lượng bản ghi của 5 bảng.
3. Kiểm tra trạng thái các bảng bằng `CHECK TABLE`.
4. Kiểm tra view `bang_diem`.
5. Truy vấn dữ liệu từ view.
6. Kiểm tra email sinh viên trong database sau Restore.
7. Đối chiếu email sinh viên trong database gốc.

Các câu lệnh trong file chủ yếu phục vụ mục đích đọc và kiểm tra dữ liệu, không thực hiện thay đổi dữ liệu.

## 11. Danh sách hình ảnh minh chứng

Các hình ảnh được lưu tại:

`evidence/`

| STT | Tên file | Nội dung |
|---:|---|---|
| 01 | `01_mysql_environment.jpg` | Môi trường MySQL |
| 02 | `02_database_structure.webp` | Cấu trúc database |
| 03 | `03_data_record_counts.jpg` | Số lượng bản ghi ban đầu |
| 04 | `04_data_integrity_check.jpg` | Kiểm tra dữ liệu ban đầu |
| 05 | `05_backup_tool_and_directory.jpg` | Công cụ backup và thư mục lưu |
| 06 | `06_mysql_connection_info.jpg` | Thông tin kết nối MySQL |
| 07 | `07_full_backup_script.jpg` | Nội dung script Full Backup |
| 08 | `08_backup_execution.jpg` | Quá trình thực hiện backup |
| 09 | `09_backup_file_validation.jpg` | Kiểm tra file backup |
| 10 | `10_restore_file_preparation.jpg` | Chuẩn bị file Restore |
| 11 | `11_restore_process.jpg` | Quá trình Restore |
| 12 | `12_restored_structure.jpg` | Cấu trúc database sau Restore |
| 13 | `13_data_comparison.jpg` | So sánh dữ liệu giữa hai database |
| 14 | `14_integrity_verification.jpg` | Kiểm tra tính toàn vẹn |
| 15 | `15_update_test.jpg` | Mô phỏng UPDATE dữ liệu |
| 16 | `16_restore_verification.jpg` | Kiểm tra kết quả Restore |
| 17 | `17_final_data_verification.jpg` | Kiểm tra dữ liệu cuối cùng |

## 12. Kết luận

Đã thực hiện các công việc Full Backup và kiểm tra khả năng khôi phục dữ liệu trên MySQL.

Các kết quả đạt được:

1. Tạo thành công bản Full Backup cho database `uni`.
2. Kiểm tra file backup thông qua kích thước, SHA256 và nội dung file.
3. Khôi phục thành công dữ liệu vào database thử nghiệm `uni_restore_test`.
4. Xác nhận cấu trúc và số lượng bản ghi sau Restore trùng khớp với database gốc.
5. Kiểm tra tính toàn vẹn của các bảng và view.
6. Mô phỏng UPDATE dữ liệu và khôi phục thành công về trạng thái ban đầu.
7. Giữ nguyên database gốc trong quá trình thử nghiệm.
8. Chuẩn bị các script và file SQL để hỗ trợ tái hiện và kiểm tra quy trình.

**Kết luận:** Quy trình Full Backup và Restore trên MySQL đã được thực hiện thành công. Kết quả kiểm tra cho thấy bản backup có thể sử dụng để khôi phục dữ liệu về trạng thái ban đầu, đáp ứng mục tiêu nhiệm vụ.