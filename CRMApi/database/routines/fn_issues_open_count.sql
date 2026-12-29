-- How many reports about questions are still open. p_subject_ids is the same limit as in fn_issues_list.
select app_drop_routine('fn_issues_open_count');

create function fn_issues_open_count(p_tenant_id uuid, p_subject_ids uuid[])
returns integer
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return (select count(*)::integer
            from question_issues i
            join questions q on q.id = i.question_id
            where i.tenant_id = p_tenant_id
              and i.status = 'open'
              and (p_subject_ids is null or q.subject_id = any (p_subject_ids)));
end;
$$;
