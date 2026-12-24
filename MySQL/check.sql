USE uni;

-- Đối chiếu số dòng và tổng CRC32 của từng bảng với dữ liệu mẫu cố định.
WITH audit AS (
    SELECT 'departments' AS tbl, COUNT(*) AS n,
           SUM(CRC32(CONCAT_WS('|', department_id, department_name))) AS sig,
           5 AS expected_n, 10933351487 AS expected_sig
    FROM departments
    UNION ALL
    SELECT 'courses' AS tbl, COUNT(*) AS n,
           SUM(CRC32(CONCAT_WS('|', course_id, course_code, course_name, credits, department_id))) AS sig,
           200 AS expected_n, 448343297596 AS expected_sig
    FROM courses
    UNION ALL
    SELECT 'students' AS tbl, COUNT(*) AS n,
           SUM(CRC32(CONCAT_WS('|', student_id, full_name, email, admission_year, department_id))) AS sig,
           10000 AS expected_n, 21680524614076 AS expected_sig
    FROM students
    UNION ALL
    SELECT 'enrollments' AS tbl, COUNT(*) AS n,
           SUM(CRC32(CONCAT_WS('|', enrollment_id, student_id, course_id, academic_year, semester))) AS sig,
           100000 AS expected_n, 214995548680301 AS expected_sig
    FROM enrollments
    UNION ALL
    SELECT 'grades' AS tbl, COUNT(*) AS n,
           SUM(CRC32(CONCAT_WS('|', enrollment_id, midterm, final_exam, overall))) AS sig,
           100000 AS expected_n, 215439321165127 AS expected_sig
    FROM grades
), totals AS (
    SELECT MAX(CASE WHEN tbl = 'departments' THEN n END) AS departments,
           MAX(CASE WHEN tbl = 'courses' THEN n END) AS courses,
           MAX(CASE WHEN tbl = 'students' THEN n END) AS students,
           MAX(CASE WHEN tbl = 'enrollments' THEN n END) AS enrollments,
           MAX(CASE WHEN tbl = 'grades' THEN n END) AS grades,
           SUM(n) AS total_rows,
           COALESCE(GROUP_CONCAT(CASE WHEN n <> expected_n OR sig <> expected_sig
                                    THEN tbl END ORDER BY tbl), '') AS changed_tables
    FROM audit
), issues AS (
    SELECT COUNT(*) AS errors
    FROM enrollments e
    LEFT JOIN students s ON s.student_id = e.student_id
    LEFT JOIN courses c ON c.course_id = e.course_id
    LEFT JOIN grades g ON g.enrollment_id = e.enrollment_id
    WHERE s.student_id IS NULL OR c.course_id IS NULL OR g.enrollment_id IS NULL
       OR s.department_id <> c.department_id
       OR e.academic_year <> 2025
       OR g.overall <> ROUND(g.midterm * 0.4 + g.final_exam * 0.6, 1)
), loads AS (
    SELECT COUNT(*) AS wrong_load
    FROM (
        SELECT s.student_id
        FROM students s LEFT JOIN enrollments e ON s.student_id = e.student_id
        GROUP BY s.student_id
        HAVING SUM(e.semester = 1) <> 5 OR SUM(e.semester = 2) <> 5
            OR COUNT(DISTINCT e.course_id) <> 10
    ) AS bad
)
SELECT t.*, i.errors, l.wrong_load,
       CASE WHEN t.changed_tables = '' AND i.errors = 0 AND l.wrong_load = 0
            THEN 'PASS' ELSE 'FAIL' END AS result
FROM totals t CROSS JOIN issues i CROSS JOIN loads l;
