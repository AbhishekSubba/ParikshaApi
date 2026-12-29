-- The summary of one job, without the file. Only the person who uploaded the sheet can see it.
-- Returns no row otherwise.
select app_drop_routine('fn_import_get');

create function fn_import_get(p_tenant_id uuid, p_user_id uuid, p_id uuid)
returns table (
    id uuid,
    kind text,
    file_name text,
    sheet_name text,
    size_bytes bigint,
    status text,
    total_rows integer,
    valid_rows integer,
    error_rows integer,
    duplicate_rows integer,
    imported_rows integer,
    errors_truncated boolean,
    created_at timestamptz)
language sql
stable
as $$
    select j.id, j.kind, j.file_name, j.sheet_name, j.size_bytes, j.status,
           j.total_rows, j.valid_rows, j.error_rows, j.duplicate_rows, j.imported_rows, j.errors_truncated, j.created_at
    from import_jobs j
    where j.id = p_id
      and j.tenant_id = p_tenant_id
      and j.created_by = p_user_id
$$;
