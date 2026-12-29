-- The problems found in a sheet, in row order. Only the person who uploaded the sheet can read them.
select app_drop_routine('fn_import_errors');

create function fn_import_errors(p_tenant_id uuid, p_user_id uuid, p_id uuid)
returns table (row_number integer, column_name text, message text, fix text)
language sql
stable
as $$
    select e.row_number, e.column_name, e.message, e.fix
    from import_job_errors e
    join import_jobs j on j.id = e.job_id
    where e.job_id = p_id
      and e.tenant_id = p_tenant_id
      and j.created_by = p_user_id
    order by e.row_number, e.id
$$;
