-- =============================================================================
-- Member 3: Batch 2 Simulation (T1 -> T2)
-- Target schema: Member 1 (departments, courses, students, enrollments, grades)
-- Safety: Transactional, deterministic IDs/prefixes, NO DROP or TRUNCATE.
--
-- Summary of changes:
--   - INSERT 500 students (student_id 100501..101000, email prefix 'm3_b2_sv...')
--   - INSERT 2,500 enrollments (enrollment_id 1002501..1005000, year 2026 sem 2)
--   - INSERT 2,000 grades (enrollment_id 1002501..1004500; 500 left pending)
--   - UPDATE 500 students (101..350 overlapping Batch 1, plus 601..850)
--   - UPDATE 500 grades inserted in Batch 1 (enrollment_id 1000001..1000500)
-- =============================================================================

\set ON_ERROR_STOP on

BEGIN;
SET LOCAL search_path = public, pg_catalog;

-- 1. Insert 500 new students for Batch 2
INSERT INTO students (student_id, full_name, email, admission_year, department_id)
SELECT
    i AS student_id,
    'M3 Batch2 Student ' || i AS full_name,
    'm3_b2_sv' || i || '@student.example' AS email,
    2026::smallint AS admission_year,
    1 + ((i - 100501) % 5) AS department_id
FROM generate_series(100501, 101000) AS g(i);

-- 2. Insert 2,500 semester-2 enrollments (5 courses per Batch 2 student, matching department)
INSERT INTO enrollments (enrollment_id, student_id, course_id, academic_year, semester)
SELECT
    1002500 + ((s.student_id - 100501) * 5) + k AS enrollment_id,
    s.student_id,
    ((s.department_id - 1) * 40) + 5 + k AS course_id,
    2026::smallint AS academic_year,
    2::smallint AS semester
FROM students s
CROSS JOIN generate_series(1, 5) AS g(k)
WHERE s.student_id BETWEEN 100501 AND 101000
ORDER BY 1;

-- 3. Insert 2,000 grades for Batch 2 enrollments (leaving 1004501..1005000 pending)
INSERT INTO grades (enrollment_id, midterm, final_exam)
SELECT
    e.enrollment_id,
    round(((50 + ((e.enrollment_id * 13) % 41)) / 10.0)::numeric, 1) AS midterm,
    round(((45 + ((e.enrollment_id * 17) % 46)) / 10.0)::numeric, 1) AS final_exam
FROM enrollments e
WHERE e.enrollment_id BETWEEN 1002501 AND 1004500
ORDER BY e.enrollment_id;

-- 4. Update 500 existing students (250 overlapping Batch 1 + 250 newly updated)
UPDATE students
SET email = 'sv' || student_id || '.b2@student.example'
WHERE (student_id BETWEEN 101 AND 350)
   OR (student_id BETWEEN 601 AND 850);

-- 5. Update 500 grades originally inserted in Batch 1
UPDATE grades
SET
    midterm = LEAST(10.0, round(midterm + 0.5, 1)),
    final_exam = LEAST(10.0, round(final_exam + 0.5, 1))
WHERE enrollment_id BETWEEN 1000001 AND 1000500;

COMMIT;
