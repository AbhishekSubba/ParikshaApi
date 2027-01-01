-- Who got one plan, the newest first, at most 500.
select app_drop_routine('fn_student_plans_list');

create function fn_student_plans_list(p_plan_id uuid)
returns table (
    id uuid,
    student_name text,
    student_email text,
    price_paid numeric,
    valid_from timestamptz,
    valid_until timestamptz,
    status text,
    given_by_name text,
    created_at timestamptz)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select sp.id, u.full_name, u.email, sp.price_paid, sp.valid_from, sp.valid_until, sp.status, g.full_name, sp.created_at
    from student_plans sp
    join users u on u.id = sp.student_id
    left join users g on g.id = sp.given_by
    where sp.plan_id = p_plan_id
    order by sp.created_at desc, sp.id
    limit 500;
end;
$$;
