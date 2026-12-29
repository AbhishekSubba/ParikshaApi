-- Changes the name, tagline and status. Description and features change only when given.
-- Returns false for an unknown series.
select app_drop_routine('fn_series_update');

create function fn_series_update(
    p_tenant_id uuid,
    p_user_id uuid,
    p_id uuid,
    p_name text,
    p_tagline text,
    p_status text,
    p_description_html text default null,
    p_features text[] default null)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
begin
    update test_series s
    set name = btrim(p_name),
        tagline = coalesce(p_tagline, s.tagline),
        status = p_status,
        description_html = coalesce(p_description_html, s.description_html),
        features = coalesce(p_features, s.features),
        published_at = case when p_status = 'published' and s.published_at is null then now() else s.published_at end,
        updated_by = p_user_id
    where s.id = p_id
      and s.tenant_id = p_tenant_id
      and s.deleted_at is null;

    return found;
end;
$$;
