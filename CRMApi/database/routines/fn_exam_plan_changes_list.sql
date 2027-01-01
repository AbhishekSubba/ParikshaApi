-- The change log of plans and free tests, the newest first, at most p_limit rows.
select app_drop_routine('fn_exam_plan_changes_list');

create function fn_exam_plan_changes_list(p_limit integer)
returns table (
    action text,
    subject text,
    student_name text,
    old_value text,
    new_value text,
    changed_by_name text,
    created_at timestamptz)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select c.action, c.subject, s.full_name, c.old_value::text, c.new_value::text, u.full_name, c.created_at
    from exam_plan_changes c
    left join users s on s.id = c.student_id
    left join users u on u.id = c.changed_by
    order by c.seq desc
    limit least(greatest(p_limit, 1), 500);
end;
$$;
