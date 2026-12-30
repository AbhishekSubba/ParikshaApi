-- Series for a drop-down. No prices, so teachers can use it too. Archived series are left out.
select app_drop_routine('fn_series_options');

create function fn_series_options(p_tenant_id uuid)
returns table (id uuid, name text, exam_code text, kind text)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    select s.id, s.name, e.code, s.kind
    from test_series s
    join exams e on e.id = s.exam_id
    where s.tenant_id = p_tenant_id
      and s.deleted_at is null
      and s.status <> 'archived'
    order by s.display_order, s.created_at, s.id;
end;
$$;
