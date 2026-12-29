-- Gives every institute that has no subjects yet the starting subjects and topics. The API calls this
-- at start-up, so an institute created before the content module existed is not left with an empty
-- question bank. Platform call.
select app_drop_routine('sp_taxonomy_backfill');

create procedure sp_taxonomy_backfill()
language plpgsql
as $$
declare
    r record;
begin
    for r in
        select t.id
        from tenants t
        where t.deleted_at is null
          and not exists (select 1 from subjects s where s.tenant_id = t.id)
    loop
        call sp_taxonomy_seed_defaults(r.id);
    end loop;
end;
$$;
