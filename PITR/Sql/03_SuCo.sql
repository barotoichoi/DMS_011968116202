-- Mô phỏng ghi nhầm có COMMIT trong database thử, giữ nguyên tất cả các khóa ngoại.
UPDATE public.students SET email = 'tv4err@example.com'
WHERE student_id = 1 AND email = 'tv4ok@example.com';
