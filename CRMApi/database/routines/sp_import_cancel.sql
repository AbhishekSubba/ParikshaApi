-- Throws a checked sheet away. Does nothing when the job is not waiting for confirmation.
select app_drop_routine('sp_import_cancel');

create procedure sp_import_cancel(p_tenant_id uuid, p_user_id uuid, p_id uuid)
language plpgsql
as $$
begin
    update import_jobs j
    set status = 'cancelled', file_content = null
    where j.id = p_id
      and j.tenant_id = p_tenant_id
      and j.created_by = p_user_id
      and j.status = 'previewed';
end;
$$;
