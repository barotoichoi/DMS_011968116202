-- Chỉ đọc. Chạy trên hai kết nối MySQL Workbench ở bước 7.
USE uni;
SELECT @@port AS port, DATABASE() AS db, @@log_bin AS binary_logging,
       @@binlog_format AS log_format, @@server_id AS server_id;
SELECT student_id, email FROM students WHERE student_id=1;
SELECT COUNT(*) AS total_students FROM students;
