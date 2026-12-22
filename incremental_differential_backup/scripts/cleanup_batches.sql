-- =============================================================================
-- Member 3: Safe Cleanup Script (Reverts Batch 1 & Batch 2 to initial state)
-- Target schema: Member 1 (departments, courses, students, enrollments, grades)
-- Safety: Deletes/reverts ONLY Member 3 deterministic ID ranges/markers.
--         NO DROP or TRUNCATE statements.
-- =============================================================================

\set ON_ERROR_STOP on

BEGIN;
SET LOCAL search_path = public, pg_catalog;

DELETE FROM grades
WHERE enrollment_id BETWEEN 1000001 AND 1005000;

DELETE FROM enrollments
WHERE enrollment_id BETWEEN 1000001 AND 1005000;

DELETE FROM students
WHERE student_id BETWEEN 100001 AND 101000;

UPDATE students
SET email = 'sv' || student_id || '@student.example'
WHERE student_id BETWEEN 101 AND 850
  AND email ~ '^sv[0-9]+\.b[12]@student\.example$';

ANALYZE students, enrollments, grades;

COMMIT;
