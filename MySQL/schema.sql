-- MySQL 8.4 | Chạy một lần khi chưa có database uni.
SET NAMES utf8mb4;
CREATE DATABASE uni CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
USE uni;

CREATE TABLE departments (
    department_id INT PRIMARY KEY,
    department_name VARCHAR(100) NOT NULL UNIQUE
) ENGINE=InnoDB;

CREATE TABLE students (
    student_id INT PRIMARY KEY,
    full_name VARCHAR(100) NOT NULL,
    email VARCHAR(120) NOT NULL UNIQUE,
    admission_year SMALLINT NOT NULL CHECK (admission_year >= 2000),
    department_id INT NOT NULL,
    FOREIGN KEY (department_id) REFERENCES departments(department_id)
) ENGINE=InnoDB;

CREATE TABLE courses (
    course_id INT PRIMARY KEY,
    course_code VARCHAR(16) NOT NULL UNIQUE,
    course_name VARCHAR(150) NOT NULL,
    credits TINYINT NOT NULL CHECK (credits BETWEEN 1 AND 5),
    department_id INT NOT NULL,
    FOREIGN KEY (department_id) REFERENCES departments(department_id)
) ENGINE=InnoDB;

CREATE TABLE enrollments (
    enrollment_id INT PRIMARY KEY,
    student_id INT NOT NULL,
    course_id INT NOT NULL,
    academic_year SMALLINT NOT NULL CHECK (academic_year >= 2000),
    semester TINYINT NOT NULL CHECK (semester IN (1,2)),
    UNIQUE (student_id, course_id, academic_year, semester),
    FOREIGN KEY (student_id) REFERENCES students(student_id),
    FOREIGN KEY (course_id) REFERENCES courses(course_id)
) ENGINE=InnoDB;

CREATE TABLE grades (
    enrollment_id INT PRIMARY KEY,
    midterm DECIMAL(3,1) NOT NULL CHECK (midterm BETWEEN 0 AND 10),
    final_exam DECIMAL(3,1) NOT NULL CHECK (final_exam BETWEEN 0 AND 10),
    overall DECIMAL(3,1) GENERATED ALWAYS AS
        (ROUND(midterm * 0.4 + final_exam * 0.6, 1)) STORED,
    FOREIGN KEY (enrollment_id) REFERENCES enrollments(enrollment_id)
) ENGINE=InnoDB;

CREATE SQL SECURITY INVOKER VIEW bang_diem AS
SELECT s.student_id AS ma_sv, s.full_name AS ho_ten, d.department_name AS khoa,
 e.academic_year AS nam_bat_dau, e.semester AS hoc_ky, c.course_id,
 c.course_code AS ma_mon, c.course_name AS ten_mon, g.midterm AS giua_ky,
 g.final_exam AS cuoi_ky, g.overall AS tong_ket,
 CASE WHEN g.enrollment_id IS NULL THEN 'Chờ điểm' ELSE 'Đã có điểm' END AS trang_thai
FROM enrollments e JOIN students s USING(student_id)
JOIN departments d ON d.department_id=s.department_id
JOIN courses c ON c.course_id=e.course_id
LEFT JOIN grades g ON g.enrollment_id=e.enrollment_id;
