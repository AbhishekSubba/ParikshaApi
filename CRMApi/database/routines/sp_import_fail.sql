-- Marks a job that was being saved as failed and drops its file. The person can upload the sheet again.
select app_drop_routine('sp_import_fail');

create procedure sp_import_fail(p_tenant_id uuid, p_id uuid)
language plpgsql
as $$
begin
    update import_jobs j
    set status = 'failed', file_content = null, completed_at = now()
    where j.id = p_id
      and j.tenant_id = p_tenant_id
      and j.status = 'processing';
end;
$$;
