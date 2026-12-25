# Quản lý sinh viên · MySQL 8.4

Cơ sở dữ liệu `uni` dùng cho bài thực hành sao lưu và phục hồi. Mỗi lần nạp trên máy mới, nhóm sử dụng cùng **100 sinh viên** và **200 kết quả học tập**. Dữ liệu giả lập được lưu sẵn trong các lệnh `INSERT`.

## Khởi tạo

**Nếu máy đã có `uni`**, đừng nạp chồng dữ liệu. [check.sql](check.sql) chỉ báo PASS cho bộ mẫu 100 sinh viên này. Bộ cài dành cho máy chưa có database này.

Mở terminal trong thư mục `MySQL` chứa [setup.sql](setup.sql). Chạy lệnh sau với MySQL Command Line Client. Thay `root` nếu dùng tài khoản khác có quyền tạo database.

```sh
mysql --default-character-set=utf8mb4 -u root -p < setup.sql
```

Trên Windows, dùng **Command Prompt (CMD)** cho lệnh trên. Nếu chưa thêm MySQL vào PATH, dùng đường dẫn mặc định trong CMD.

```cmd
"C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe" --default-character-set=utf8mb4 -u root -p < setup.sql
```

Nếu dùng **MySQL Workbench**, mở và chạy lần lượt ba file dưới đây. Dừng khi có lỗi. Lệnh `SOURCE` trong `setup.sql` dành cho chương trình `mysql` dòng lệnh.

| Thứ tự | File | Chức năng |
|---|---|---|
| 1 | [schema.sql](schema.sql) | Tạo database, 5 bảng, các ràng buộc và view `bang_diem` |
| 2 | [data.sql](data.sql) | Nạp dữ liệu cố định trong một giao dịch |
| 3 | [check.sql](check.sql) | Đối chiếu số dòng, tổng CRC32 và quy tắc đăng ký học phần |

## Kết quả cần đạt

| Bảng | Dữ liệu | Số dòng |
|---|---|---:|
| `departments` | Khoa | 5 |
| `students` | Sinh viên | 100 |
| `courses` | Học phần | 10 |
| `enrollments` | Đăng ký học phần | 200 |
| `grades` | Kết quả học tập | 200 |
| **Tổng** | | **515** |

Khi dữ liệu khớp mẫu, `result` là **PASS**, `changed_tables` trống, `errors` và `wrong_load` đều bằng 0. Nếu có **FAIL**, xem tên bảng trong `changed_tables` và hai cột lỗi. Tổng CRC32 giúp phát hiện sai lệch nhưng không bảo đảm phát hiện mọi thay đổi.

## Sơ đồ quan hệ

![Năm bảng trong database uni](ERD.png)

Mỗi khoa có 20 sinh viên và 2 học phần đại diện. Mỗi sinh viên học 1 môn mỗi kỳ trong năm học 2025–2026. Mỗi lượt đăng ký có tối đa một kết quả. Bộ mẫu đã có đủ điểm cho cả hai kỳ. Điểm tổng kết được làm tròn đến một chữ số thập phân từ 40% điểm giữa kỳ và 60% điểm cuối kỳ.

## Truy vấn mẫu

Chọn database trước khi chạy các truy vấn.

```sql
USE uni;
```

### Bảng điểm cá nhân

```sql
SELECT ma_sv, ho_ten, hoc_ky, ma_mon, ten_mon,
       giua_ky, cuoi_ky, tong_ket, trang_thai
FROM bang_diem
WHERE ma_sv = 1
ORDER BY hoc_ky, course_id;
```

### Danh sách môn học

```sql
SELECT c.course_id, c.course_code, c.course_name,
       c.credits, d.department_name
FROM courses c
JOIN departments d USING (department_id)
ORDER BY c.course_id;
```

### Danh sách sinh viên

```sql
SELECT s.student_id, s.full_name,
       s.admission_year, d.department_name
FROM students s
JOIN departments d USING (department_id)
ORDER BY s.student_id
LIMIT 100;
```

### Bảng điểm theo môn

```sql
SELECT ma_sv, ho_ten, ten_mon,
       giua_ky, cuoi_ky, tong_ket, trang_thai
FROM bang_diem
WHERE ma_mon = 'CNTT101'
ORDER BY ma_sv
LIMIT 100;
```
