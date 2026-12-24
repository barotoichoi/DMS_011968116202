-- =====================================================
-- DATA VERIFICATION
-- Project: Simulate the Backup and Recovery of Database
-- DBMS: MySQL 8.0
-- =====================================================

-- 1. Kiem tra database
SHOW DATABASES LIKE 'uni';
SHOW DATABASES LIKE 'uni_restore_test';

-- 2. So sanh so luong ban ghi giua hai database
SELECT
    'departments' AS table_name,
    (SELECT COUNT(*) FROM uni.departments) AS original_count,
    (SELECT COUNT(*) FROM uni_restore_test.departments) AS restored_count;

SELECT
    'courses' AS table_name,
    (SELECT COUNT(*) FROM uni.courses) AS original_count,
    (SELECT COUNT(*) FROM uni_restore_test.courses) AS restored_count;

SELECT
    'students' AS table_name,
    (SELECT COUNT(*) FROM uni.students) AS original_count,
    (SELECT COUNT(*) FROM uni_restore_test.students) AS restored_count;

SELECT
    'enrollments' AS table_name,
    (SELECT COUNT(*) FROM uni.enrollments) AS original_count,
    (SELECT COUNT(*) FROM uni_restore_test.enrollments) AS restored_count;

SELECT
    'grades' AS table_name,
    (SELECT COUNT(*) FROM uni.grades) AS original_count,
    (SELECT COUNT(*) FROM uni_restore_test.grades) AS restored_count;

-- 3. Kiem tra cau truc va tinh trang cac bang
CHECK TABLE
    uni_restore_test.departments,
    uni_restore_test.courses,
    uni_restore_test.students,
    uni_restore_test.enrollments,
    uni_restore_test.grades;

-- 4. Kiem tra view
CHECK TABLE uni_restore_test.bang_diem;

-- 5. Truy van thu du lieu tu view
SELECT *
FROM uni_restore_test.bang_diem
LIMIT 5;

-- 6. Kiem tra email sinh vien sau khi Restore
SELECT student_id, full_name, email
FROM uni_restore_test.students
WHERE student_id = 1;

-- 7. Kiem tra email sinh vien trong database goc
SELECT student_id, full_name, email
FROM uni.students
WHERE student_id = 1;