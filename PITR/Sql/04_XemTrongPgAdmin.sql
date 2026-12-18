-- Tùy chọn. Chỉ đọc trong Query Tool trên cả hai kết nối ở bước 7.
SELECT inet_server_port() AS port, current_database() AS db, pg_is_in_recovery() AS recovering;
SELECT student_id, email FROM public.students WHERE student_id = 1;
SELECT count(*) AS total_students FROM public.students;
