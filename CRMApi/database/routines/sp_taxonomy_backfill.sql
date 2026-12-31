-- Gives the platform the starting subjects and topics when it has none. The API calls this at start-up. Platform call.
select app_drop_routine('sp_taxonomy_backfill');

create procedure sp_taxonomy_backfill()
language plpgsql
as $$
begin
    if exists (select 1 from platform_profile) and not exists (select 1 from subjects) then
        call sp_taxonomy_seed_defaults();
    end if;
end;
$$;
