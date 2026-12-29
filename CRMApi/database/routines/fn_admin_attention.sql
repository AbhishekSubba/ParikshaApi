-- What on the admin home screen needs attention, in one row:
--   failed_import_rows   rows the latest finished import (in the last 7 days) skipped
--   reported_questions   open reports about questions (limited to p_subject_ids when given)
--   incomplete_*         the soonest-opening draft or scheduled test that still lacks questions, with the first short section
--   draft_count          tests still in draft, and draft_latest_by the person who changed one last
select app_drop_routine('fn_admin_attention');

create function fn_admin_attention(p_tenant_id uuid, p_now timestamptz, p_subject_ids uuid[])
returns table (
    failed_import_rows integer,
    reported_questions integer,
    incomplete_test_id uuid,
    incomplete_test_name text,
    incomplete_missing integer,
    incomplete_section text,
    incomplete_opens_at timestamptz,
    draft_count integer,
    draft_latest_by text)
language plpgsql
stable
as $$
#variable_conflict use_column
declare
    v_failed integer;
    v_test_id uuid;
    v_test_name text;
    v_missing integer;
    v_section text;
    v_opens timestamptz;
    v_drafts integer;
    v_by text;
begin
    select coalesce((select j.error_rows
                     from import_jobs j
                     where j.tenant_id = p_tenant_id
                       and j.status = 'completed'
                       and j.error_rows > 0
                       and j.created_at >= p_now - interval '7 days'
                     order by j.created_at desc
                     limit 1), 0)
    into v_failed;

    with sec as (
        select t.id as test_id, t.name as test_name, t.opens_at as test_opens, s.name as section_name, s.display_order,
               greatest(s.question_count - (select count(*) from test_questions tq where tq.section_id = s.id), 0)::integer as missing
        from tests t
        join test_sections s on s.test_id = t.id
        where t.tenant_id = p_tenant_id
          and t.deleted_at is null
          and t.status in ('draft', 'scheduled')
          and t.opens_at is not null
          and t.opens_at >= p_now - interval '1 day'
    ),
    pick as (
        select x.test_id, x.test_name, x.test_opens, sum(x.missing)::integer as missing
        from sec x
        group by x.test_id, x.test_name, x.test_opens
        having sum(x.missing) > 0
        order by x.test_opens, x.test_id
        limit 1
    )
    select p.test_id, p.test_name, p.missing, p.test_opens,
           (select y.section_name from sec y where y.test_id = p.test_id and y.missing > 0 order by y.display_order limit 1)
    into v_test_id, v_test_name, v_missing, v_opens, v_section
    from pick p;

    select count(*)::integer,
           (select coalesce(u.full_name, '')
            from tests d
            left join users u on u.id = coalesce(d.updated_by, d.created_by)
            where d.tenant_id = p_tenant_id and d.deleted_at is null and d.status = 'draft'
            order by d.updated_at desc, d.id
            limit 1)
    into v_drafts, v_by
    from tests t
    where t.tenant_id = p_tenant_id and t.deleted_at is null and t.status = 'draft';

    return query select v_failed,
                        fn_issues_open_count(p_tenant_id, p_subject_ids),
                        v_test_id,
                        v_test_name,
                        coalesce(v_missing, 0),
                        v_section,
                        v_opens,
                        coalesce(v_drafts, 0),
                        v_by;
end;
$$;
