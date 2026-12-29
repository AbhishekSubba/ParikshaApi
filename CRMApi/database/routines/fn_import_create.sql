-- Stores a checked sheet and its problems. Sheets that were checked more than a day ago and never
-- confirmed are cleared first, so an abandoned upload does not keep its file. p_errors is a json array of
-- {row, column_name, message, fix}. Returns the new job id.
select app_drop_routine('fn_import_create');

create function fn_import_create(
    p_tenant_id uuid,
    p_id uuid,
    p_user_id uuid,
    p_kind text,
    p_file_name text,
    p_sheet_name text,
    p_size_bytes bigint,
    p_content bytea,
    p_total_rows integer,
    p_valid_rows integer,
    p_error_rows integer,
    p_duplicate_rows integer,
    p_errors_truncated boolean,
    p_errors jsonb)
returns uuid
language plpgsql
as $$
begin
    update import_jobs j
    set file_content = null, status = 'cancelled'
    where j.tenant_id = p_tenant_id
      and j.status = 'previewed'
      and j.created_at < now() - interval '24 hours';

    insert into import_jobs (id, tenant_id, kind, file_name, sheet_name, size_bytes, file_content, status,
                             total_rows, valid_rows, error_rows, duplicate_rows, errors_truncated, created_by)
    values (p_id, p_tenant_id, p_kind, p_file_name, p_sheet_name, p_size_bytes, p_content, 'previewed',
            p_total_rows, p_valid_rows, p_error_rows, p_duplicate_rows, p_errors_truncated, p_user_id);

    insert into import_job_errors (tenant_id, job_id, row_number, column_name, message, fix)
    select p_tenant_id, p_id, e.row, e.column_name, e.message, coalesce(e.fix, '')
    from jsonb_to_recordset(coalesce(p_errors, '[]'::jsonb)) as e(row integer, column_name text, message text, fix text);

    return p_id;
end;
$$;
