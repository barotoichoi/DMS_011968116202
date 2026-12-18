-- 01. BẢNG ĐIỂM CÁ NHÂN
-- Xem điểm từng môn theo học kỳ. Đổi ma_sv để tra sinh viên khác.

SELECT ma_sv, ho_ten, hoc_ky, ma_mon, ten_mon,
       giua_ky, cuoi_ky, tong_ket, trang_thai
FROM bang_diem
WHERE ma_sv = 1
ORDER BY hoc_ky, course_id;


-- 02. DANH SÁCH MÔN HỌC
-- Xem mã môn, tên môn, số tín chỉ và khoa phụ trách theo thứ tự ID.

SELECT c.course_id, c.course_code, c.course_name,
       c.credits, d.department_name
FROM courses c
JOIN departments d USING (department_id)
ORDER BY c.course_id;


-- 03. DANH SÁCH SINH VIÊN
-- Xem 100 sinh viên đầu tiên theo mã, kèm năm nhập học và tên khoa.

SELECT s.student_id, s.full_name,
       s.admission_year, d.department_name
FROM students s
JOIN departments d USING (department_id)
ORDER BY s.student_id
LIMIT 100;


-- 04. BẢNG ĐIỂM THEO MÔN
-- Xem tối đa 100 sinh viên của một môn. Đổi 'CNTT101' để chọn môn khác.

SELECT ma_sv, ho_ten, ten_mon,
       giua_ky, cuoi_ky, tong_ket, trang_thai
FROM bang_diem
WHERE ma_mon = 'CNTT101'
ORDER BY ma_sv
LIMIT 100;


-- 05. KIỂM TRA TÍNH TOÀN VẸN DỮ LIỆU
-- Chạy toàn bộ từ WITH đến dấu chấm phẩy cuối cùng.
-- Nếu dữ liệu đạt tất cả điều kiện bên dưới, cột passed sẽ hiện true.

WITH n AS (
    -- Đếm số dòng trong từng bảng.
    SELECT (SELECT count(*) FROM departments) AS departments,
           (SELECT count(*) FROM students)    AS students,
           (SELECT count(*) FROM courses)     AS courses,
           (SELECT count(*) FROM enrollments) AS enrollments,
           (SELECT count(*) FROM grades)      AS grades
),
a AS (
    -- pending là số lượt đăng ký chưa có điểm.
    -- errors đếm lượt sai khoa, thiếu điểm kỳ 1 hoặc có điểm ngoài thang 0–10.
    SELECT count(*) FILTER (
               WHERE g.enrollment_id IS NULL
           ) AS pending,
           count(*) FILTER (
               WHERE s.department_id <> c.department_id
                  OR (e.semester = 1 AND g.enrollment_id IS NULL)
                  OR g.overall NOT BETWEEN 0 AND 10
           ) AS errors
    FROM enrollments e
    JOIN students s USING (student_id)
    JOIN courses c ON c.course_id = e.course_id
    LEFT JOIN grades g ON g.enrollment_id = e.enrollment_id
),
b AS (
    -- Mỗi sinh viên cần học 5 môn mỗi kỳ và 10 môn khác nhau cả năm.
    SELECT count(*) AS wrong_load
    FROM (
        SELECT s.student_id
        FROM students s
        LEFT JOIN enrollments e USING (student_id)
        GROUP BY s.student_id
        HAVING count(*) FILTER (WHERE semester = 1) <> 5
            OR count(*) FILTER (WHERE semester = 2) <> 5
            OR count(DISTINCT course_id) <> 10
    ) x
)

-- Đối chiếu kết quả với bộ dữ liệu mẫu gồm 1.000.000 dòng.
SELECT n.*,
       departments + students + courses + enrollments + grades AS total_rows,
       a.*,
       b.*,
       (departments = 5
        AND students = 49000
        AND courses = 200
        AND enrollments = 490000
        AND grades = 460795
        AND pending = 29205
        AND errors = 0
        AND wrong_load = 0) AS passed
FROM n
CROSS JOIN a
CROSS JOIN b;
