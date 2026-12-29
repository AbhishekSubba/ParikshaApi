-- Marks a report as dealt with. Resolving one that is resolved already is not an error. code: ok or not_found.
-- p_subject_ids is the same limit as in fn_issues_list: a limited teacher cannot resolve a report outside their subjects.
select app_drop_routine('fn_issues_resolve');

create function fn_issues_resolve(p_tenant_id uuid, p_issue_id uuid, p_user_id uuid, p_subject_ids uuid[], p_now timestamptz)
returns text
language plpgsql
as $$
#variable_conflict use_column
begin
    if not exists (select 1
                   from question_issues i
                   join questions q on q.id = i.question_id
                   where i.id = p_issue_id
                     and i.tenant_id = p_tenant_id
                     and (p_subject_ids is null or q.subject_id = any (p_subject_ids))) then
        return 'not_found';
    end if;

    update question_issues
    set status = 'resolved', resolved_by = p_user_id, resolved_at = p_now
    where id = p_issue_id and tenant_id = p_tenant_id and status = 'open';

    return 'ok';
end;
$$;
