-- Makes a plan (p_is_new) or changes one, and logs it. p_items is a JSON list of {examCode | seriesId, freeTests}. Returns:
--   ok | not_found | duplicate_name | unknown_item (no such exam, or not a test series that is sold)
--   | locked (a student already got this plan, or is paying for it now, so what it holds stays; make a new plan instead)
select app_drop_routine('fn_exam_plans_save');

create function fn_exam_plans_save(
    p_user_id uuid,
    p_id uuid,
    p_is_new boolean,
    p_name text,
    p_summary text,
    p_price numeric,
    p_is_on_sale boolean,
    p_items jsonb)
returns text
language plpgsql
as $$
#variable_conflict use_column
declare
    v_old jsonb;
    v_held_before text;
    v_held_after text;
begin
    -- One at a time, so a plan cannot be given while what it holds changes.
    perform pg_advisory_xact_lock(hashtextextended('exam_plans', 24));

    if not p_is_new then
        select jsonb_build_object('name', p.name, 'summary', p.summary, 'price', p.price, 'onSale', p.is_on_sale,
                                  'items', (select l.items::jsonb from fn_exam_plans_list(false) l where l.id = p.id))
        into v_old
        from exam_plans p where p.id = p_id;
        if v_old is null then
            return 'not_found';
        end if;
    end if;

    if exists (select 1 from exam_plans p where lower(p.name) = lower(btrim(p_name)) and p.id <> p_id) then
        return 'duplicate_name';
    end if;

    if exists (select 1
               from jsonb_to_recordset(p_items) as x("examCode" text, "seriesId" uuid)
               where (x."examCode" is null) = (x."seriesId" is null)
                  or (x."examCode" is not null and not exists (select 1 from exams e where e.code = x."examCode"))
                  or (x."seriesId" is not null and not exists (select 1 from test_series s
                                                               where s.id = x."seriesId" and s.kind = 'test-series' and s.deleted_at is null))) then
        return 'unknown_item';
    end if;

    if not p_is_new and (exists (select 1 from student_plans sp where sp.plan_id = p_id)
                         or exists (select 1 from payments pay
                                    where pay.exam_plan_id = p_id and pay.status = 'created' and pay.created_at > now() - interval '30 minutes')) then
        select string_agg(coalesce(i.exam_id::text, i.series_id::text), ',' order by coalesce(i.exam_id::text, i.series_id::text))
        into v_held_before
        from exam_plan_items i where i.plan_id = p_id;

        select string_agg(coalesce(e.id::text, x."seriesId"::text), ',' order by coalesce(e.id::text, x."seriesId"::text))
        into v_held_after
        from jsonb_to_recordset(p_items) as x("examCode" text, "seriesId" uuid)
        left join exams e on e.code = x."examCode";

        if v_held_before is distinct from v_held_after then
            return 'locked';
        end if;
    end if;

    if p_is_new then
        insert into exam_plans (id, name, summary, price, is_on_sale, created_by, updated_by)
        values (p_id, btrim(p_name), p_summary, p_price, p_is_on_sale, p_user_id, p_user_id);
    else
        update exam_plans p
        set name = btrim(p_name), summary = p_summary, price = p_price, is_on_sale = p_is_on_sale, updated_by = p_user_id
        where p.id = p_id;

        delete from exam_plan_items i where i.plan_id = p_id;
    end if;

    insert into exam_plan_items (plan_id, exam_id, series_id, free_tests, position)
    select p_id, e.id, (x.item ->> 'seriesId')::uuid, (x.item ->> 'freeTests')::smallint, x.n::smallint
    from jsonb_array_elements(p_items) with ordinality as x(item, n)
    left join exams e on e.code = x.item ->> 'examCode';

    insert into exam_plan_changes (action, plan_id, subject, old_value, new_value, changed_by)
    values (case when p_is_new then 'plan-created' else 'plan-updated' end, p_id, btrim(p_name), v_old,
            jsonb_build_object('name', btrim(p_name), 'summary', p_summary, 'price', p_price, 'onSale', p_is_on_sale,
                               'items', (select l.items::jsonb from fn_exam_plans_list(false) l where l.id = p_id)),
            p_user_id);

    return 'ok';
end;
$$;
