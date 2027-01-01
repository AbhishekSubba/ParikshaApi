-- The plans with what each one holds and how often it was given. p_on_sale_only leaves out the plans that are switched off.
-- items is a JSON list in the order the Admin gave: examCode or seriesId, the series' name, and freeTests (null means all of the exam's).
select app_drop_routine('fn_exam_plans_list');

create function fn_exam_plans_list(p_on_sale_only boolean)
returns table (
    id uuid,
    name text,
    summary text,
    price numeric,
    validity_months integer,
    is_on_sale boolean,
    times_given integer,
    items text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select p.id, p.name, p.summary, p.price, p.validity_months::integer, p.is_on_sale,
           (select count(*)::integer from student_plans sp where sp.plan_id = p.id),
           coalesce((select jsonb_agg(jsonb_build_object(
                                'examCode', e.code,
                                'seriesId', i.series_id,
                                'seriesName', s.name,
                                'freeTests', i.free_tests) order by i.position)
                     from exam_plan_items i
                     left join exams e on e.id = i.exam_id
                     left join test_series s on s.id = i.series_id
                     where i.plan_id = p.id), '[]'::jsonb)::text
    from exam_plans p
    where p.is_on_sale or not p_on_sale_only
    order by p.price, p.name, p.id;
end;
$$;
