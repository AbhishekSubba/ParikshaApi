-- The details a template can use for one student, as a json object keyed by variable name. A detail the student does not have
-- is left out, and a template that needs it is not sent to that student.
--   Student name  the full name
--   Batch name    the batch the student is in now
--   Amount        what the first open fee instalment still asks, with the rupee sign
--   Due date      the day that instalment is due, "6 Dec 2026"
--   Test name     the next test of a series the student holds that has not opened yet
--   Test time     when that test opens, in Indian time, "Sun 6 Dec, 9:00 am"
select app_drop_routine('fn_wa_student_values');

create function fn_wa_student_values(p_tenant_id uuid, p_student_id uuid)
returns jsonb
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_name text;
    v_batch text;
    v_amount numeric;
    v_due date;
    v_test text;
    v_test_at timestamptz;
begin
    select u.full_name into v_name
    from users u
    where u.id = p_student_id and u.tenant_id = p_tenant_id and u.deleted_at is null;

    v_batch := fn_student_batch_name(p_tenant_id, p_student_id);

    select i.amount - i.paid_amount, i.due_on into v_amount, v_due
    from fee_plans fp
    join fee_instalments i on i.plan_id = fp.id
    where fp.student_id = p_student_id
      and fp.tenant_id = p_tenant_id
      and fp.status = 'active'
      and fp.deleted_at is null
      and i.paid_amount < i.amount
    order by i.no
    limit 1;

    select t.name, t.opens_at into v_test, v_test_at
    from tests t
    join series_subscriptions s on s.series_id = t.series_id
    where s.student_id = p_student_id
      and s.status = 'active'
      and s.valid_from <= now()
      and s.valid_until > now()
      and t.tenant_id = p_tenant_id
      and t.deleted_at is null
      and t.status in ('scheduled', 'live')
      and t.opens_at > now()
    order by t.opens_at, t.id
    limit 1;

    return jsonb_strip_nulls(jsonb_build_object(
        'Student name', v_name,
        'Batch name', v_batch,
        'Amount', fn_wa_inr(v_amount),
        'Due date', to_char(v_due, 'FMDD Mon YYYY'),
        'Test name', v_test,
        'Test time', to_char(v_test_at at time zone 'Asia/Kolkata', 'Dy FMDD Mon, FMHH12:MI am')));
end;
$$;
