-- Mở Query Tool của uni. Chạy toàn bộ một lần.
BEGIN;
SET LOCAL search_path = public, pg_catalog;

CREATE TABLE departments (
 department_id integer PRIMARY KEY,
 department_name text NOT NULL UNIQUE
);
CREATE TABLE students (
 student_id integer PRIMARY KEY,
 full_name text NOT NULL,
 email text NOT NULL UNIQUE,
 admission_year smallint NOT NULL CHECK (admission_year >= 2000),
 department_id integer NOT NULL REFERENCES departments(department_id)
);
CREATE TABLE courses (
 course_id integer PRIMARY KEY,
 course_code text NOT NULL UNIQUE,
 course_name text NOT NULL,
 credits smallint NOT NULL CHECK (credits BETWEEN 1 AND 5),
 department_id integer NOT NULL REFERENCES departments(department_id)
);
CREATE TABLE enrollments (
 enrollment_id integer PRIMARY KEY,
 student_id integer NOT NULL REFERENCES students(student_id),
 course_id integer NOT NULL REFERENCES courses(course_id),
 academic_year smallint NOT NULL CHECK (academic_year >= 2022),
 semester smallint NOT NULL CHECK (semester IN (1,2)),
 UNIQUE(student_id,course_id,academic_year,semester)
);
-- Một lượt đăng ký có thể chưa có điểm hoặc có một kết quả.
CREATE TABLE grades (
 enrollment_id integer PRIMARY KEY REFERENCES enrollments(enrollment_id),
 midterm numeric(3,1) NOT NULL CHECK (midterm BETWEEN 0 AND 10),
 final_exam numeric(3,1) NOT NULL CHECK (final_exam BETWEEN 0 AND 10),
 overall numeric(3,1) GENERATED ALWAYS AS
   (round(midterm * 0.4 + final_exam * 0.6,1)) STORED
);
INSERT INTO departments VALUES (1,'Công nghệ thông tin'),
(2,'Kế toán'),
(3,'Ngôn ngữ Anh'),
(4,'Du lịch'),
(5,'Cơ khí');
INSERT INTO courses VALUES (1,'CNTT101','Nhập môn lập trình',3,1),
(2,'CNTT102','Toán rời rạc',3,1),
(3,'CNTT103','Đại số tuyến tính',3,1),
(4,'CNTT104','Kiến trúc máy tính',3,1),
(5,'CNTT105','Nhập môn công nghệ thông tin',2,1),
(6,'CNTT106','Lập trình hướng đối tượng',3,1),
(7,'CNTT107','Cấu trúc dữ liệu',3,1),
(8,'CNTT108','Xác suất thống kê',3,1),
(9,'CNTT109','Cơ sở dữ liệu',3,1),
(10,'CNTT110','Mạng máy tính',2,1),
(11,'CNTT201','Hệ điều hành',3,1),
(12,'CNTT202','Phân tích thuật toán',3,1),
(13,'CNTT203','Lập trình web',3,1),
(14,'CNTT204','Hệ quản trị cơ sở dữ liệu',3,1),
(15,'CNTT205','Công nghệ phần mềm',2,1),
(16,'CNTT206','Lập trình di động',3,1),
(17,'CNTT207','Trí tuệ nhân tạo',3,1),
(18,'CNTT208','Phân tích thiết kế hệ thống',3,1),
(19,'CNTT209','An toàn thông tin',3,1),
(20,'CNTT210','Kiểm thử phần mềm',2,1),
(21,'CNTT301','Học máy',3,1),
(22,'CNTT302','Điện toán đám mây',3,1),
(23,'CNTT303','Hệ phân tán',3,1),
(24,'CNTT304','Đồ họa máy tính',3,1),
(25,'CNTT305','Khai phá dữ liệu',2,1),
(26,'CNTT306','Xử lý ảnh',3,1),
(27,'CNTT307','Dữ liệu lớn',3,1),
(28,'CNTT308','Xử lý ngôn ngữ tự nhiên',3,1),
(29,'CNTT309','Thiết kế giao diện',3,1),
(30,'CNTT310','Quản lý dự án phần mềm',2,1),
(31,'CNTT401','Thị giác máy tính',3,1),
(32,'CNTT402','Kỹ thuật dữ liệu',3,1),
(33,'CNTT403','Kiến trúc phần mềm',3,1),
(34,'CNTT404','Hệ thống nhúng',3,1),
(35,'CNTT405','Đồ án chuyên ngành',2,1),
(36,'CNTT406','Hệ thống gợi ý',3,1),
(37,'CNTT407','Tối ưu truy vấn',3,1),
(38,'CNTT408','Đạo đức nghề nghiệp',3,1),
(39,'CNTT409','Thực tập doanh nghiệp',3,1),
(40,'CNTT410','Khóa luận tốt nghiệp',5,1),
(41,'KT101','Nguyên lý kế toán',3,2),
(42,'KT102','Kinh tế vi mô',3,2),
(43,'KT103','Toán kinh tế',3,2),
(44,'KT104','Pháp luật đại cương',3,2),
(45,'KT105','Tin học văn phòng',2,2),
(46,'KT106','Kế toán tài chính 1',3,2),
(47,'KT107','Kinh tế vĩ mô',3,2),
(48,'KT108','Thống kê kinh tế',3,2),
(49,'KT109','Luật doanh nghiệp',3,2),
(50,'KT110','Tài chính tiền tệ',2,2),
(51,'KT201','Kế toán tài chính 2',3,2),
(52,'KT202','Nguyên lý kiểm toán',3,2),
(53,'KT203','Kế toán chi phí',3,2),
(54,'KT204','Thuế đại cương',3,2),
(55,'KT205','Tài chính doanh nghiệp',2,2),
(56,'KT206','Kế toán quản trị',3,2),
(57,'KT207','Kế toán thuế',3,2),
(58,'KT208','Kiểm soát nội bộ',3,2),
(59,'KT209','Kế toán thương mại',3,2),
(60,'KT210','Phân tích báo cáo tài chính',2,2),
(61,'KT301','Kế toán ngân hàng',3,2),
(62,'KT302','Kế toán công',3,2),
(63,'KT303','Kiểm toán tài chính',3,2),
(64,'KT304','Hệ thống thông tin kế toán',3,2),
(65,'KT305','Lập dự toán',2,2),
(66,'KT306','Kế toán quốc tế',3,2),
(67,'KT307','Kế toán xây dựng',3,2),
(68,'KT308','Kiểm toán nội bộ',3,2),
(69,'KT309','Phần mềm kế toán',3,2),
(70,'KT310','Quản trị vốn',2,2),
(71,'KT401','Kế toán hợp nhất',3,2),
(72,'KT402','Kiểm toán hoạt động',3,2),
(73,'KT403','Kế toán môi trường',3,2),
(74,'KT404','Quản trị rủi ro',3,2),
(75,'KT405','Thực hành sổ sách',2,2),
(76,'KT406','Chuẩn mực báo cáo quốc tế',3,2),
(77,'KT407','Kế toán số',3,2),
(78,'KT408','Đạo đức kế toán',3,2),
(79,'KT409','Thực tập kế toán',3,2),
(80,'KT410','Khóa luận kế toán',5,2),
(81,'NN101','Ngữ âm tiếng Anh',3,3),
(82,'NN102','Ngữ pháp cơ bản',3,3),
(83,'NN103','Nghe 1',3,3),
(84,'NN104','Nói 1',3,3),
(85,'NN105','Đọc 1',2,3),
(86,'NN106','Viết 1',3,3),
(87,'NN107','Nghe 2',3,3),
(88,'NN108','Nói 2',3,3),
(89,'NN109','Đọc 2',3,3),
(90,'NN110','Ngữ pháp nâng cao',2,3),
(91,'NN201','Viết 2',3,3),
(92,'NN202','Dẫn luận ngôn ngữ',3,3),
(93,'NN203','Từ vựng học',3,3),
(94,'NN204','Giao tiếp liên văn hóa',3,3),
(95,'NN205','Thuyết trình tiếng Anh',2,3),
(96,'NN206','Cú pháp học',3,3),
(97,'NN207','Viết học thuật',3,3),
(98,'NN208','Ngữ nghĩa học',3,3),
(99,'NN209','Văn hóa Anh',3,3),
(100,'NN210','Lý thuyết dịch',2,3),
(101,'NN301','Biên dịch 1',3,3),
(102,'NN302','Phiên dịch 1',3,3),
(103,'NN303','Văn hóa Mỹ',3,3),
(104,'NN304','Văn học Anh',3,3),
(105,'NN305','Tiếng Anh thương mại',2,3),
(106,'NN306','Biên dịch 2',3,3),
(107,'NN307','Phiên dịch 2',3,3),
(108,'NN308','Văn học Mỹ',3,3),
(109,'NN309','Ngữ dụng học',3,3),
(110,'NN310','Tiếng Anh du lịch',2,3),
(111,'NN401','Dịch hội nghị',3,3),
(112,'NN402','Dịch văn học',3,3),
(113,'NN403','Phân tích diễn ngôn',3,3),
(114,'NN404','Phương pháp giảng dạy',3,3),
(115,'NN405','Tiếng Anh pháp lý',2,3),
(116,'NN406','Dịch nghe nhìn',3,3),
(117,'NN407','Biên tập tiếng Anh',3,3),
(118,'NN408','Dịch chuyên ngành',3,3),
(119,'NN409','Thực tập biên phiên dịch',3,3),
(120,'NN410','Khóa luận ngôn ngữ',5,3),
(121,'DL101','Tổng quan du lịch',3,4),
(122,'DL102','Địa lý du lịch',3,4),
(123,'DL103','Lịch sử Việt Nam',3,4),
(124,'DL104','Văn hóa Việt Nam',3,4),
(125,'DL105','Giao tiếp du lịch',2,4),
(126,'DL106','Kinh tế du lịch',3,4),
(127,'DL107','Tâm lý du khách',3,4),
(128,'DL108','Di sản văn hóa',3,4),
(129,'DL109','Du lịch sinh thái',3,4),
(130,'DL110','Tiếng Anh lữ hành',2,4),
(131,'DL201','Nghiệp vụ hướng dẫn',3,4),
(132,'DL202','Quản trị khách sạn',3,4),
(133,'DL203','Nghiệp vụ lễ tân',3,4),
(134,'DL204','Du lịch cộng đồng',3,4),
(135,'DL205','Tuyến điểm miền Bắc',2,4),
(136,'DL206','Thiết kế tour',3,4),
(137,'DL207','Nghiệp vụ nhà hàng',3,4),
(138,'DL208','Quản lý lưu trú',3,4),
(139,'DL209','Văn hóa ẩm thực',3,4),
(140,'DL210','Tuyến điểm miền Trung',2,4),
(141,'DL301','Điều hành tour',3,4),
(142,'DL302','Marketing du lịch',3,4),
(143,'DL303','Tổ chức sự kiện',3,4),
(144,'DL304','Luật du lịch',3,4),
(145,'DL305','Tuyến điểm miền Nam',2,4),
(146,'DL306','Quản trị điểm đến',3,4),
(147,'DL307','Du lịch quốc tế',3,4),
(148,'DL308','Quản trị khu nghỉ dưỡng',3,4),
(149,'DL309','Vận chuyển du lịch',3,4),
(150,'DL310','Định giá tour',2,4),
(151,'DL401','Du lịch bền vững',3,4),
(152,'DL402','Kinh doanh lữ hành',3,4),
(153,'DL403','Quản trị dịch vụ',3,4),
(154,'DL404','Quản lý chất lượng tour',3,4),
(155,'DL405','Du lịch số',2,4),
(156,'DL406','Phát triển sản phẩm du lịch',3,4),
(157,'DL407','Quy hoạch du lịch',3,4),
(158,'DL408','Xử lý tình huống du lịch',3,4),
(159,'DL409','Thực tập lữ hành',3,4),
(160,'DL410','Khóa luận du lịch',5,4),
(161,'CK101','Vẽ kỹ thuật',3,5),
(162,'CK102','Giải tích',3,5),
(163,'CK103','Vật lý kỹ thuật',3,5),
(164,'CK104','Nhập môn cơ khí',3,5),
(165,'CK105','Hình họa',2,5),
(166,'CK106','Cơ học lý thuyết',3,5),
(167,'CK107','Vật liệu học',3,5),
(168,'CK108','Kỹ thuật điện',3,5),
(169,'CK109','Thực tập nguội',3,5),
(170,'CK110','Vẽ trên máy tính',2,5),
(171,'CK201','Sức bền vật liệu',3,5),
(172,'CK202','Nguyên lý máy',3,5),
(173,'CK203','Nhiệt động lực học',3,5),
(174,'CK204','Dung sai đo lường',3,5),
(175,'CK205','Công nghệ kim loại',2,5),
(176,'CK206','Chi tiết máy',3,5),
(177,'CK207','Cơ học chất lỏng',3,5),
(178,'CK208','Kỹ thuật hàn',3,5),
(179,'CK209','Thực tập tiện',3,5),
(180,'CK210','Truyền nhiệt',2,5),
(181,'CK301','Công nghệ chế tạo máy',3,5),
(182,'CK302','Máy công cụ',3,5),
(183,'CK303','Kỹ thuật thủy lực',3,5),
(184,'CK304','Thực tập phay',3,5),
(185,'CK305','Đồ án chi tiết máy',2,5),
(186,'CK306','Lập trình CNC',3,5),
(187,'CK307','Thiết kế khuôn',3,5),
(188,'CK308','Kỹ thuật khí nén',3,5),
(189,'CK309','Kỹ thuật điều khiển',3,5),
(190,'CK310','Bảo trì thiết bị',2,5),
(191,'CK401','Robot công nghiệp',3,5),
(192,'CK402','Tự động hóa sản xuất',3,5),
(193,'CK403','Mô phỏng cơ khí',3,5),
(194,'CK404','Đồ gá',3,5),
(195,'CK405','Thiết kế máy',2,5),
(196,'CK406','Đo lường công nghiệp',3,5),
(197,'CK407','Gia công chính xác',3,5),
(198,'CK408','An toàn lao động',3,5),
(199,'CK409','Thực tập nhà máy',3,5),
(200,'CK410','Đồ án tốt nghiệp',5,5);

-- Mã băm giúp phân bố tên ổn định giữa các lần tạo dữ liệu.
WITH seed AS (
 SELECT i,decode(md5('sv-'||i),'hex') h FROM generate_series(1,49000) g(i)
)
INSERT INTO students
SELECT i,
 (ARRAY['Nguyễn','Trần','Lê','Phạm','Hoàng','Vũ','Đặng','Bùi','Đỗ','Hồ','Ngô','Dương','Lý','Đinh','Đào','Mai','Trương','Võ','Cao','Phan','Tạ','Hà','Tô','Trịnh','Lâm','Châu','Đoàn','Lưu','Quách','Huỳnh','Vương','Phùng'])[1+get_byte(h,0)%32]
 ||' '|| CASE WHEN get_byte(h,1)%2=0 THEN
 (ARRAY['Minh','Quốc','Đức','Đình','Gia','Hoàng','Xuân','Hữu','Trọng','Anh','Duy','Văn','Thanh','Công','Quang','Nhật','Ngọc','Thành','Thế','Bảo'])[1+get_byte(h,2)%20]
 ||' '||(ARRAY['Khang','Huy','Kiệt','Nam','Long','Hải','Sơn','Đạt','Khoa','Khôi','Tùng','An','Phong','Lâm','Tâm','Thịnh','Phúc','Tuấn','Dũng','Vinh','Thắng','Tú','Khánh','Quân','Bình','Trí','Nhân','Bách','Hưng','Việt'])[1+get_byte(h,3)%30]
 ELSE
 (ARRAY['Ngọc','Thùy','Khánh','Thanh','Minh','Bảo','Quỳnh','Phương','Thảo','Hồng','Thu','Hà','Mai','Kim','Hoài','Diệu','Như','Nhã','Gia','Thiên'])[1+get_byte(h,2)%20]
 ||' '||(ARRAY['Anh','Hân','Linh','Chi','Trang','Uyên','Nhi','Hương','Vy','Ngân','An','Yến','Thư','Trâm','Tiên','Dung','Tú','Giang','Lan','Nga','Hạnh','Oanh','Huệ','Nguyên','Hiền','Châu','Ánh','My','Quyên','Lam'])[1+get_byte(h,3)%30] END,
 'sv'||i||'@student.example',2025-((i-1)/5)%4,1+(i-1)%5 FROM seed ORDER BY i;

-- Mỗi khoa có 40 môn chia theo 4 năm. Dữ liệu đăng ký chỉ xét năm 2025–2026.
INSERT INTO enrollments
SELECT (student_id-1)*10+k,student_id,
 (department_id-1)*40+(2025-admission_year)*10+k,2025,1+(k-1)/5
FROM students CROSS JOIN generate_series(1,10) g(k) ORDER BY 1;

-- Chọn 29.205 lượt học kỳ 2 chờ điểm, ưu tiên các môn cuối kỳ.
-- Hai điểm thành phần cùng phụ thuộc vào mức học lực giả lập của sinh viên.
WITH pending AS (
 SELECT enrollment_id FROM enrollments WHERE semester=2
 ORDER BY course_id%5=0 DESC, md5(enrollment_id::text) LIMIT 29205
), seed AS MATERIALIZED (
 SELECT e.enrollment_id,decode(md5('diem'||e.enrollment_id),'hex') h,
        get_byte(decode(md5('luc'||e.student_id),'hex'),0)%31 AS base
 FROM enrollments e LEFT JOIN pending p USING(enrollment_id)
 WHERE p.enrollment_id IS NULL
)
INSERT INTO grades(enrollment_id,midterm,final_exam)
SELECT enrollment_id,
 (30+base+get_byte(h,0)%21+get_byte(h,1)%21)/10.0,
 (25+base+get_byte(h,2)%26+get_byte(h,3)%21)/10.0
FROM seed ORDER BY enrollment_id;
CREATE INDEX idx_students_department ON students(department_id);
CREATE INDEX idx_courses_department ON courses(department_id);
CREATE INDEX idx_enrollments_course ON enrollments(course_id);

CREATE VIEW bang_diem AS
SELECT s.student_id AS ma_sv, s.full_name AS ho_ten, d.department_name AS khoa,
 e.academic_year AS nam_bat_dau, e.semester AS hoc_ky, c.course_id,
 c.course_code AS ma_mon, c.course_name AS ten_mon, g.midterm AS giua_ky,
 g.final_exam AS cuoi_ky, g.overall AS tong_ket,
 CASE WHEN g.enrollment_id IS NULL THEN 'Chờ điểm' ELSE 'Đã có điểm' END AS trang_thai
FROM enrollments e JOIN students s USING(student_id)
JOIN departments d ON d.department_id=s.department_id
JOIN courses c ON c.course_id=e.course_id
LEFT JOIN grades g ON g.enrollment_id=e.enrollment_id;
ANALYZE departments,students,courses,enrollments,grades;
COMMIT;
