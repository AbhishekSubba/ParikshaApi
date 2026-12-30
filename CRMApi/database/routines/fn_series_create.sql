-- Starts a series as a draft. The slug is made unique here: "jee-main-2027", then "jee-main-2027-2".
-- p_kind is test-series or previous-year. A previous-year series is free for everyone, so its price must be 0.
-- Raises PK021 for an unknown exam code.
select app_drop_routine('fn_series_create');

create function fn_series_create(
    p_tenant_id uuid,
    p_user_id uuid,
    p_id uuid,
    p_exam_code text,
    p_slug_base text,
    p_name text,
    p_tagline text,
    p_description_html text,
    p_features text[],
    p_price numeric,
    p_mrp numeric,
    p_validity_months integer,
    p_free_test_count integer,
    p_kind text default 'test-series')
returns table (id uuid, slug text)
language plpgsql
as $$
#variable_conflict use_column
declare
    v_exam_id uuid;
    v_slug text := p_slug_base;
    v_n integer := 1;
begin
    select e.id into v_exam_id from exams e where e.code = p_exam_code;
    if v_exam_id is null then
        raise exception 'Unknown exam %', p_exam_code using errcode = 'PK021';
    end if;

    while exists (select 1 from test_series s where s.tenant_id = p_tenant_id and s.slug = v_slug and s.deleted_at is null) loop
        v_n := v_n + 1;
        v_slug := left(p_slug_base, 70) || '-' || v_n;
    end loop;

    insert into test_series (id, tenant_id, exam_id, slug, name, tagline, description_html, features, status,
                             price, mrp, validity_months, free_test_count, kind, display_order, created_by, updated_by)
    values (p_id, p_tenant_id, v_exam_id, v_slug, btrim(p_name), coalesce(p_tagline, ''), coalesce(p_description_html, ''),
            coalesce(p_features, array[]::text[]), 'draft', p_price, p_mrp, p_validity_months, p_free_test_count, p_kind,
            coalesce((select max(s.display_order) from test_series s where s.tenant_id = p_tenant_id), 0) + 1,
            p_user_id, p_user_id);

    return query select p_id, v_slug;
end;
$$;
