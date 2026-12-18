-- Dùng ở cả bốn mốc. Luôn truy vấn đúng bảng của uni trong cụm tạm.
SELECT (SELECT email::text FROM public.students WHERE student_id=1),
       (SELECT count(*) FROM public.departments),
       (SELECT count(*) FROM public.courses),
       (SELECT count(*) FROM public.students),
       (SELECT count(*) FROM public.enrollments),
       (SELECT count(*) FROM public.grades),
       (SELECT count(*) FROM public.enrollments e WHERE NOT EXISTS
          (SELECT 1 FROM public.grades g WHERE g.enrollment_id=e.enrollment_id)),
       (SELECT count(*) FROM public.courses c LEFT JOIN public.departments d USING(department_id)
          WHERE d.department_id IS NULL)
     + (SELECT count(*) FROM public.students s LEFT JOIN public.departments d USING(department_id)
          WHERE d.department_id IS NULL)
     + (SELECT count(*) FROM public.enrollments e LEFT JOIN public.students s USING(student_id)
          WHERE s.student_id IS NULL)
     + (SELECT count(*) FROM public.enrollments e LEFT JOIN public.courses c USING(course_id)
          WHERE c.course_id IS NULL)
     + (SELECT count(*) FROM public.grades g LEFT JOIN public.enrollments e USING(enrollment_id)
          WHERE e.enrollment_id IS NULL),
       (SELECT md5(string_agg(md5(to_jsonb(s)::text), '' ORDER BY s.student_id))
        FROM public.students s);
