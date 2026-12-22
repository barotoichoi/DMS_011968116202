-- Một hàng kết quả tại mỗi mốc A, B, C, D. C# tính thêm SHA-256 của bảng students.
SELECT (SELECT email FROM students WHERE student_id=1) AS email,
       (SELECT COUNT(*) FROM departments) AS departments,
       (SELECT COUNT(*) FROM courses) AS courses,
       (SELECT COUNT(*) FROM students) AS students,
       (SELECT COUNT(*) FROM enrollments) AS enrollments,
       (SELECT COUNT(*) FROM grades) AS grades_count,
       (SELECT COUNT(*) FROM enrollments e LEFT JOIN grades g USING(enrollment_id)
          WHERE g.enrollment_id IS NULL) AS pending,
       (SELECT COUNT(*) FROM courses c LEFT JOIN departments d USING(department_id)
          WHERE d.department_id IS NULL)
     + (SELECT COUNT(*) FROM students s LEFT JOIN departments d USING(department_id)
          WHERE d.department_id IS NULL)
     + (SELECT COUNT(*) FROM enrollments e LEFT JOIN students s USING(student_id)
          WHERE s.student_id IS NULL)
     + (SELECT COUNT(*) FROM enrollments e LEFT JOIN courses c USING(course_id)
          WHERE c.course_id IS NULL)
     + (SELECT COUNT(*) FROM grades g LEFT JOIN enrollments e USING(enrollment_id)
          WHERE e.enrollment_id IS NULL) AS invalid_references;
