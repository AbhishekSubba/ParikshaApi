-- Takes a checked sheet for saving. Moves the job from previewed to processing and returns the file, in
-- one step, so two clicks on "Import" cannot save the rows twice. Returns no row when the job is
-- unknown, belongs to someone else, was already used, or was checked more than a day ago.
select app_drop_routine('fn_import_claim');

create function fn_import_claim(p_tenant_id uuid, p_user_id uuid, p_id uuid)
returns table (kind text, file_name text, file_content bytea)
language sql
as $$
    update import_jobs j
    set status = 'processing', started_at = now()
    where j.id = p_id
      and j.tenant_id = p_tenant_id
      and j.created_by = p_user_id
      and j.status = 'previewed'
      and j.file_content is not null
      and j.created_at > now() - interval '24 hours'
    returning j.kind, j.file_name, j.file_content
$$;
