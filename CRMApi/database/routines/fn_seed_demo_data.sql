-- Fills a demo institute with believable data, once: ten more students, three batches, fee plans with payments and receipts,
-- nine leads in every stage, two published test series with a coupon, a test, and the WhatsApp templates. It uses the same
-- routines the application uses, so what it makes obeys every rule the screens do.
--   p_admin_id  the institute's admin: the one who "did" it all
--   p_today     today in India. Every date is counted from it, so the data is "current" whenever it is made.
-- Returns one row. code is 'ok', 'already_seeded' (the institute already has a batch, so nothing was touched), 'no_staff' (no counsellor
-- and no admin to look after the leads) or 'email_taken' (a demo address belongs to another institute; nothing was made).
-- Never called in Production: the SeedService only calls it when Seed:DemoData is on.
select app_drop_routine('fn_seed_demo_data');

create function fn_seed_demo_data(p_tenant_id uuid, p_admin_id uuid, p_today date)
returns table (code text, students integer, batches integer, leads integer, payments integer, tests integer)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_counsellor uuid;
    v_counsellor_name text;
    v_jee_series uuid := gen_random_uuid();
    v_neet_series uuid := gen_random_uuid();
    v_jee_batch uuid := gen_random_uuid();
    v_neet_batch uuid := gen_random_uuid();
    v_ssc_batch uuid := gen_random_uuid();
    v_names text[] := array['Ishaan Verma', 'Ananya Iyer', 'Kabir Singh', 'Meera Nair', 'Rohan Deshmukh',
                            'Saanvi Gupta', 'Vihaan Patel', 'Tara Menon', 'Arjun Reddy', 'Zoya Khan'];
    v_cities text[] := array['Pune', 'Kota', 'Pune', 'Nashik', 'Pune', 'Kota', 'Mumbai', 'Pune', 'Nagpur', 'Pune'];
    v_ids uuid[] := array[]::uuid[];
    v_demo uuid[];
    v_jee uuid[];
    v_neet uuid[];
    v_ssc uuid[];
    v_id uuid;
    v_plan uuid;
    v_i integer;
    v_students integer := 0;
    v_payments integer := 0;
    v_leads integer := 0;
    v_tests integer := 0;
    v_phone text;
    v_questions uuid[];
    v_sections jsonb;
    v_rules jsonb;
    v_subject text;
    v_opens timestamptz;
    v_test uuid := gen_random_uuid();
    v_row record;
begin
    perform pg_advisory_xact_lock(hashtextextended('seed-demo-' || p_tenant_id::text, 0));

    if exists (select 1 from batches b where b.tenant_id = p_tenant_id and b.deleted_at is null) then
        return query select 'already_seeded'::text, 0, 0, 0, 0, 0;
        return;
    end if;

    select u.id, u.full_name into v_counsellor, v_counsellor_name
    from users u
    where u.tenant_id = p_tenant_id and u.role = 'Counsellor' and u.deleted_at is null
    order by u.created_at, u.id
    limit 1;

    if v_counsellor is null then
        -- Without a counsellor the admin looks after the leads.
        select u.id, u.full_name into v_counsellor, v_counsellor_name
        from users u where u.id = p_admin_id and u.tenant_id = p_tenant_id and u.deleted_at is null;
    end if;

    if v_counsellor is null then
        return query select 'no_staff'::text, 0, 0, 0, 0, 0;
        return;
    end if;

    -- Everything from here on is undone if one of the demo addresses already belongs to another institute (an address is one
    -- person's login in one institute only).
    begin
    -- ------------------------------------------------------------ Students (their addresses only work with the development login)
    for v_i in 1..10 loop
        v_id := gen_random_uuid();
        v_phone := '98' || lpad((50000000 + v_i * 1111)::text, 8, '0');
        perform fn_students_create(
            p_tenant_id, v_id,
            'demo.student' || (v_i + 2) || '@example.com', 'demo.student' || (v_i + 2) || '@example.com',
            v_names[v_i], v_phone, v_cities[v_i]);
        v_ids := v_ids || v_id;
        v_students := v_students + 1;
    end loop;

    select coalesce(array_agg(u.id order by u.email_key), array[]::uuid[]) into v_demo
    from users u
    where u.tenant_id = p_tenant_id and u.role = 'Student' and u.deleted_at is null
      and u.email_key in ('demo.student1@example.com', 'demo.student2@example.com');

    v_jee := v_demo || v_ids[1:5];
    v_neet := v_ids[6:8];
    v_ssc := v_ids[9:10];

    -- ------------------------------------------------------------ Test series (published) and a coupon
    perform fn_series_create(p_tenant_id, p_admin_id, v_jee_series, 'jee-main', 'jee-main-2028', 'JEE Main 2028 Test Series',
        'Practice like the real thing', '<p>Full-length mock tests with an all-India rank and percentile.</p>',
        array['25 full-length tests', 'Rank and percentile', 'Detailed solutions'], 2999, 4999, 12, 2);
    perform fn_series_update(p_tenant_id, p_admin_id, v_jee_series, 'JEE Main 2028 Test Series', null, 'published', null, null);

    perform fn_series_create(p_tenant_id, p_admin_id, v_neet_series, 'neet-ug', 'neet-ug-2027', 'NEET UG 2027 Test Series',
        'Biology first', '<p>Chapter tests and full mocks in the NEET pattern.</p>',
        array['20 full-length tests', 'Chapter-wise tests', 'Rank and percentile'], 2499, 3999, 12, 1);
    perform fn_series_update(p_tenant_id, p_admin_id, v_neet_series, 'NEET UG 2027 Test Series', null, 'published', null, null);

    perform fn_coupons_create(p_tenant_id, p_admin_id, gen_random_uuid(), v_jee_series, 'WELCOME10', 'percent', 10,
        (p_today + 60)::timestamp at time zone 'Asia/Kolkata', 100);

    -- ------------------------------------------------------------ Batches and who is in them
    perform fn_batches_create(p_tenant_id, v_jee_batch, p_admin_id, 'JEE Main 2028 - Morning', 'jee',
        'Mon to Sat, 7:00 am to 12:00 pm', 'Rajesh Kulkarni', 60, 120000, p_today - 60, array[v_jee_series]);
    perform fn_batches_create(p_tenant_id, v_neet_batch, p_admin_id, 'NEET 2027 - Evening', 'neet',
        'Mon to Sat, 4:00 pm to 8:00 pm', 'Meera Nair', 40, 150000, p_today - 45, array[v_neet_series]);
    perform fn_batches_create(p_tenant_id, v_ssc_batch, p_admin_id, 'SSC CGL Foundation', 'ssc',
        'Saturday and Sunday, 10:00 am to 2:00 pm', 'Anil Verma', 80, 24000, p_today + 14, array[]::uuid[]);

    perform fn_batches_add_students(p_tenant_id, p_admin_id, v_jee_batch, v_jee);
    perform fn_batches_add_students(p_tenant_id, p_admin_id, v_neet_batch, v_neet);
    perform fn_batches_add_students(p_tenant_id, p_admin_id, v_ssc_batch, v_ssc);

    -- ------------------------------------------------------------ Fees: a plan for each student, then the money that came in
    -- JEE: 120000 in three parts of 40000, due 50 days ago, 5 days ago and in 25 days.
    foreach v_id in array v_jee loop
        v_plan := gen_random_uuid();
        insert into fee_plans (id, tenant_id, student_id, batch_id, course_fee, total_fee)
        values (v_plan, p_tenant_id, v_id, v_jee_batch, 120000, 120000);
        insert into fee_instalments (tenant_id, plan_id, no, amount, due_on, paid_amount) values
            (p_tenant_id, v_plan, 1, 40000, p_today - 50, 0),
            (p_tenant_id, v_plan, 2, 40000, p_today - 5, 0),
            (p_tenant_id, v_plan, 3, 40000, p_today + 25, 0);
    end loop;

    -- NEET: 150000 in two parts of 75000, due 40 days ago and in 20 days.
    foreach v_id in array v_neet loop
        v_plan := gen_random_uuid();
        insert into fee_plans (id, tenant_id, student_id, batch_id, course_fee, total_fee)
        values (v_plan, p_tenant_id, v_id, v_neet_batch, 150000, 150000);
        insert into fee_instalments (tenant_id, plan_id, no, amount, due_on, paid_amount) values
            (p_tenant_id, v_plan, 1, 75000, p_today - 40, 0),
            (p_tenant_id, v_plan, 2, 75000, p_today + 20, 0);
    end loop;

    -- SSC: one payment of 24000, due in 14 days.
    foreach v_id in array v_ssc loop
        v_plan := gen_random_uuid();
        insert into fee_plans (id, tenant_id, student_id, batch_id, course_fee, total_fee)
        values (v_plan, p_tenant_id, v_id, v_ssc_batch, 24000, 24000);
        insert into fee_instalments (tenant_id, plan_id, no, amount, due_on, paid_amount)
        values (p_tenant_id, v_plan, 1, 24000, p_today + 14, 0);
    end loop;

    -- Money: (student, amount, mode, days ago, reference). The first JEE student has paid everything, the second is up to date,
    -- the third is late, the fourth has paid part of a part, and the fifth has paid nothing.
    for v_row in
        select * from (values
            (v_jee[1], 40000::numeric, 'upi', 50, 'UPI-410021'),
            (v_jee[1], 40000, 'bank-transfer', 6, 'NEFT-77820'),
            (v_jee[1], 40000, 'cash', 3, null),
            (v_jee[2], 40000, 'upi', 49, 'UPI-410377'),
            (v_jee[2], 40000, 'upi', 4, 'UPI-512004'),
            (v_jee[3], 40000, 'cash', 48, null),
            (v_jee[4], 40000, 'card', 47, null),
            (v_jee[4], 15000, 'upi', 2, 'UPI-611310'),
            (v_neet[1], 75000, 'bank-transfer', 38, 'NEFT-66210'),
            (v_neet[2], 75000, 'cheque', 36, 'CHQ-004512'),
            (v_neet[2], 75000, 'upi', 1, 'UPI-700045'),
            (v_ssc[1], 10000, 'cash', 1, null)
        ) as m(student_id, amount, mode, days_ago, reference)
    loop
        if v_row.student_id is not null then
            perform fn_fees_record_payment(
                p_tenant_id, v_row.student_id, p_admin_id, gen_random_uuid(), v_row.amount, v_row.mode,
                p_today - v_row.days_ago, v_row.reference, 'Demo payment');
            v_payments := v_payments + 1;
        end if;
    end loop;

    -- ------------------------------------------------------------ Leads, in every stage
    for v_row in
        select * from (values
            ('Aditya Bansal',  '9820011101', 'Nashik',  'Mr Bansal',   'jee-main', 2028, 'class-11', 'instagram', 108000, 30000, 4, true,  'new',         null,             1),
            ('Pooja Kulkarni', '9820011102', 'Pune',    'Mrs Kulkarni','neet-ug',  2027, 'class-12', 'walk-in',   135000, 45000, 3, true,  'contacted',   null,             2),
            ('Sameer Qureshi', '9820011103', 'Mumbai',  'Mr Qureshi',  'jee-main', 2027, 'dropper',  'referral',  120000, 40000, 3, true,  'contacted',   null,             0),
            ('Neha Joshi',     '9820011104', 'Pune',    'Mrs Joshi',   'neet-ug',  2028, 'class-11', 'website',   150000, 50000, 3, false, 'demo-booked', null,             1),
            ('Karan Malhotra', '9820011105', 'Nagpur',  'Mr Malhotra', 'jee-main', 2028, 'class-11', 'facebook',  120000, 40000, 3, true,  'demo-booked', null,             3),
            ('Divya Shetty',   '9820011106', 'Pune',    'Mrs Shetty',  'neet-ug',  2027, 'dropper',  'google',    150000, 75000, 2, true,  'negotiation', null,            -1),
            ('Rahul Chauhan',  '9820011107', 'Kota',    'Mr Chauhan',  'jee-main', 2027, 'dropper',  'referral',  120000, 60000, 2, true,  'negotiation', null,             2),
            ('Ayesha Siddiqui','9820011108', 'Pune',    'Mrs Siddiqui','ssc-cgl',  null, 'graduate', 'walk-in',    24000, 24000, 1, true,  'lost',        'fees-too-high',  null),
            ('Vivek Pawar',    '9820011109', 'Satara',  'Mr Pawar',    'bank-po',  null, 'graduate', 'instagram',  18000,  9000, 2, false, 'lost',        'not-interested', null)
        ) as l(name, phone, city, parent, exam, target_year, level, source, course_fee, admission, instalments, opt_in, stage, lost_reason, follow_days)
    loop
        v_id := gen_random_uuid();
        perform fn_leads_create(
            p_tenant_id, v_id, v_counsellor, v_counsellor_name, v_row.name, v_row.phone, null, null, v_row.city, v_row.parent,
            v_row.exam, v_row.target_year, v_row.level, v_row.source, null, null, v_counsellor,
            v_row.course_fee, v_row.admission, v_row.instalments, v_row.opt_in,
            case when v_row.follow_days is null then null
                 else ((p_today + v_row.follow_days)::timestamp + interval '11 hours') at time zone 'Asia/Kolkata' end);
        if v_row.stage <> 'new' then
            perform fn_leads_move(p_tenant_id, v_id, v_counsellor, v_counsellor_name, v_row.stage, v_row.lost_reason,
                case when v_row.stage = 'lost' then 'Demo lead' end);
        end if;
        v_leads := v_leads + 1;
    end loop;

    -- ------------------------------------------------------------ A test on the JEE series, from the sample questions
    -- Only when the institute has sample questions (the application adds them after the institute is created).
    select array_agg(q.id order by q.question_no) into v_questions
    from (select q.id, q.question_no from questions q
          where q.tenant_id = p_tenant_id and q.family = 'jee' and q.status = 'published' and q.deleted_at is null
            and q.type in ('single', 'multiple', 'numerical')
          order by q.question_no limit 8) q;

    if coalesce(array_length(v_questions, 1), 0) >= 3 then
        select s.name into v_subject
        from questions q join subjects s on s.id = q.subject_id
        where q.id = v_questions[1];

        select jsonb_agg(jsonb_build_object(
                   'question_type', t.type, 'marks_correct', 4,
                   'marks_negative', case t.type when 'single' then 1 when 'multiple' then 2 else 0 end,
                   'unattempted_marks', 0, 'partial_marking', t.type = 'multiple',
                   'partial_marks_per_option', case when t.type = 'multiple' then 1 end))
        into v_rules
        from (select distinct q.type from questions q where q.id = any (v_questions)) t;

        v_sections := jsonb_build_array(jsonb_build_object(
            'id', gen_random_uuid(), 'name', 'Section A', 'subject_name', v_subject, 'display_order', 1,
            'question_count', array_length(v_questions, 1), 'rules', v_rules, 'question_ids', to_jsonb(v_questions)));

        v_opens := ((p_today + 2)::timestamp + interval '9 hours') at time zone 'Asia/Kolkata';

        perform fn_tests_save(
            p_tenant_id, p_admin_id, v_test, true, v_jee_series, 'jee-main', 'JEE Main Mock Test 1', 'full', 60,
            array_length(v_questions, 1), 4 * array_length(v_questions, 1), 'scheduled', v_opens, v_opens + interval '30 hours', false,
            'free', array['en'], 'overall', true, true, true, 3, true, false, 2, 'immediate', v_sections, null, 'approved');
        v_tests := 1;
    end if;

    -- ------------------------------------------------------------ WhatsApp templates (the six the screen starts with)
    perform fn_wa_ensure_default_templates(p_tenant_id);

    return query select 'ok'::text, v_students, 3, v_leads, v_payments, v_tests;
    exception when unique_violation then
        return query select 'email_taken'::text, 0, 0, 0, 0, 0;
    end;
end;
$$;
