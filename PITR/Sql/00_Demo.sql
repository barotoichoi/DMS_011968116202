-- Chỉ dùng với --demo. Dữ liệu nhỏ để tập thuyết trình khi chưa có file của nhóm.
START TRANSACTION;
INSERT INTO departments VALUES (1, 'Công nghệ thông tin'),(2, 'Kế toán');
INSERT INTO courses VALUES (1,'CNTT109','Cơ sở dữ liệu',3,1),(2,'KT103','Nguyên lý kế toán',3,2);
INSERT INTO students VALUES (1,'Nguyễn Minh An','sv1@student.example',2025,1),
                            (2,'Lê Thanh Hà','sv2@student.example',2025,2);
INSERT INTO enrollments VALUES (1,1,1,2025,1),(2,2,2,2025,1);
INSERT INTO grades(enrollment_id,midterm,final_exam) VALUES (1,7.0,8.0);
COMMIT;
