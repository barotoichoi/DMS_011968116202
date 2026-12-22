-- B. Giao dịch hợp lệ sau khi đã tạo bản sao lưu.
START TRANSACTION;
UPDATE students SET email='tv4ok@example.com' WHERE student_id=1;
SELECT ROW_COUNT();
COMMIT;
