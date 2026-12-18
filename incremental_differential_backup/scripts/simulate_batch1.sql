-- =============================================================================
-- Member 3: Batch 1 Simulation (T0 -> T1)
-- Target schema: Member 1 (departments, courses, students, enrollments, grades)
-- Safety: Transactional, deterministic IDs/prefixes, NO DROP or TRUNCATE.
--
-- Summary of changes:
--   - INSERT 500 students (student_id 100001..100500, email prefix 'm3_b1_sv...')
--   - INSERT 2,500 enrollments (enrollment_id 1000001..1002500, year 2026 sem 1)
--   - INSERT 2,500 grades (enrollment_id 1000001..1002500)
--   - UPDATE 500 existing students (student_id 101..600 -> '.b1@student.example')
-- =============================================================================

\set ON_ERROR_STOP on

BEGIN;
SET LOCAL search_path = public, pg_catalog;

-- 1. Insert 500 new students for Batch 1
INSERT INTO students (student_id, full_name, email, admission_year, department_id)
SELECT
    i AS student_id,
    'M3 Batch1 Student ' || i AS full_name,
    'm3_b1_sv' || i || '@student.example' AS email,
    2026::smallint AS admission_year,
    1 + ((i - 100001) % 5) AS department_id
FROM generate_series(100001, 100500) AS g(i);

-- 2. Insert 2,500 semester-1 enrollments (5 courses per Batch 1 student, matching department)
INSERT INTO enrollments (enrollment_id, student_id, course_id, academic_year, semester)
SELECT
    1000000 + ((s.student_id - 100001) * 5) + k AS enrollment_id,
    s.student_id,
    ((s.department_id - 1) * 40) + k AS course_id,
    2026::smallint AS academic_year,
    1::smallint AS semester
FROM students s
CROSS JOIN generate_series(1, 5) AS g(k)
WHERE s.student_id BETWEEN 100001 AND 100500
ORDER BY 1;

-- 3. Insert 2,500 grades for Batch 1 enrollments (overall is GENERATED ALWAYS)
INSERT INTO grades (enrollment_id, midterm, final_exam)
SELECT
    e.enrollment_id,
    round(((50 + ((e.enrollment_id * 7) % 41)) / 10.0)::numeric, 1) AS midterm,
    round(((45 + ((e.enrollment_id * 11) % 46)) / 10.0)::numeric, 1) AS final_exam
FROM enrollments e
WHERE e.enrollment_id BETWEEN 1000001 AND 1002500
ORDER BY e.enrollment_id;

-- 4. Update 500 existing students (leaves student_id = 1 untouched)
UPDATE students
SET email = 'sv' || student_id || '.b1@student.example'
WHERE student_id BETWEEN 101 AND 600;

COMMIT;
