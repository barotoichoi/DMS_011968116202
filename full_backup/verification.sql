
-- =====================================================
-- MEMBER 2: FULL BACKUP AND DATA INTEGRITY VERIFICATION
-- Database: uni
-- DBMS: PostgreSQL 19
-- Purpose: Verify database state before and after restore
-- =====================================================


-- =====================================================
-- 1. CHECK DATABASE TABLE ROW COUNTS
-- =====================================================

SELECT 'departments' AS table_name, COUNT(*) AS total_rows
FROM departments

UNION ALL

SELECT 'courses', COUNT(*)
FROM courses

UNION ALL

SELECT 'students', COUNT(*)
FROM students

UNION ALL

SELECT 'enrollments', COUNT(*)
FROM enrollments

UNION ALL

SELECT 'grades', COUNT(*)
FROM grades;


-- =====================================================
-- 2. CHECK PENDING GRADES
-- Count enrollments without an associated grade
-- =====================================================

SELECT COUNT(*) AS pending_grades
FROM enrollments e
WHERE NOT EXISTS (
    SELECT 1
    FROM grades g
    WHERE g.enrollment_id = e.enrollment_id
);


-- =====================================================
-- 3. CHECK INVALID DATA REFERENCES
-- =====================================================

SELECT
    'courses -> departments' AS relationship,
    COUNT(*) AS invalid_count
FROM courses c
LEFT JOIN departments d
    ON c.department_id = d.department_id
WHERE d.department_id IS NULL

UNION ALL

SELECT
    'students -> departments',
    COUNT(*)
FROM students s
LEFT JOIN departments d
    ON s.department_id = d.department_id
WHERE d.department_id IS NULL

UNION ALL

SELECT
    'enrollments -> students',
    COUNT(*)
FROM enrollments e
LEFT JOIN students s
    ON e.student_id = s.student_id
WHERE s.student_id IS NULL

UNION ALL

SELECT
    'enrollments -> courses',
    COUNT(*)
FROM enrollments e
LEFT JOIN courses c
    ON e.course_id = c.course_id
WHERE c.course_id IS NULL

UNION ALL

SELECT
    'grades -> enrollments',
    COUNT(*)
FROM grades g
LEFT JOIN enrollments e
    ON g.enrollment_id = e.enrollment_id
WHERE e.enrollment_id IS NULL;


-- =====================================================
-- 4. CHECK STUDENT RECORD USED IN RECOVERY TEST
-- =====================================================

SELECT student_id, email
FROM students
WHERE student_id = 1;


-- =====================================================
-- 5. EXPECTED RESULTS
-- =====================================================

-- departments: 5
-- courses: 200
-- students: 49000
-- enrollments: 490000
-- grades: 460795
-- pending_grades: 29205
-- invalid references in checked relationships: 0
-- Original student email: sv1@student.example

-- After the milestone UPDATE, the test email should be:
-- milestone_test@example.com

-- After restoring the Full Backup, the email should return to:
-- sv1@student.example
