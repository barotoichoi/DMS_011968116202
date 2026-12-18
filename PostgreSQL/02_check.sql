-- Chỉ đọc. Kết quả mong đợi ở cột passed là true.
WITH n AS (
 SELECT (SELECT count(*) FROM departments) AS departments,
        (SELECT count(*) FROM students) AS students,
        (SELECT count(*) FROM courses) AS courses,
        (SELECT count(*) FROM enrollments) AS enrollments,
        (SELECT count(*) FROM grades) AS grades
), a AS (
 SELECT count(*) FILTER (WHERE g.enrollment_id IS NULL) AS pending,
        count(*) FILTER (WHERE s.department_id <> c.department_id
           OR (e.semester=1 AND g.enrollment_id IS NULL)
           OR g.overall NOT BETWEEN 0 AND 10) AS errors
 FROM enrollments e
 JOIN students s USING(student_id)
 JOIN courses c ON c.course_id=e.course_id
 LEFT JOIN grades g ON g.enrollment_id=e.enrollment_id
), b AS (
 SELECT count(*) AS wrong_load FROM (
   SELECT s.student_id FROM students s LEFT JOIN enrollments e USING(student_id)
   GROUP BY s.student_id
   HAVING count(*) FILTER (WHERE semester=1)<>5
       OR count(*) FILTER (WHERE semester=2)<>5 OR count(DISTINCT course_id)<>10
 ) x
)
SELECT n.*, departments+students+courses+enrollments+grades AS total_rows,
 a.*, b.*, (departments=5 AND students=49000 AND courses=200
 AND enrollments=490000 AND grades=460795 AND pending=29205
 AND errors=0 AND wrong_load=0) AS passed
FROM n CROSS JOIN a CROSS JOIN b;
