-- C. Mô phỏng ghi sai, chỉ chạy trên nguồn thử nghiệm.
START TRANSACTION;
UPDATE students SET email='tv4err@example.com'
WHERE student_id=1 AND email='tv4ok@example.com';
SELECT ROW_COUNT();
COMMIT;
