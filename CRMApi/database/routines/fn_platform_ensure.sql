-- Makes the platform row when there is none, with its default subjects and topics, and returns it. Calling it again changes nothing.
-- A SuperAdmin from before the platform row existed is attached to it. Platform call, made when the API starts.
select app_drop_routine('fn_platform_ensure');

create function fn_platform_ensure(
    p_id uuid,
    p_slug text,
    p_name text,
    p_legal_name text,
    p_contact_email text,
    p_address_line1 text,
    p_city text,
    p_state_code text,
    p_pincode text)
returns setof tenants
language plpgsql
as $$
begin
    -- Two API servers that start together must not make two platforms.
    perform pg_advisory_xact_lock(hashtextextended('pariksha-platform', 0));

    if not exists (select 1 from tenants t where t.deleted_at is null) then
        insert into tenants (id, slug, name, legal_name, status, plan, contact_email, address_line1, city, state_code, pincode)
        values (p_id, lower(p_slug), p_name, p_legal_name, 'active', 'platform', p_contact_email, p_address_line1, p_city, p_state_code, p_pincode);

        call sp_taxonomy_seed_defaults(p_id);
    end if;

    update users u
    set tenant_id = (select g.id from fn_platform_get() g)
    where u.tenant_id is null;

    return query select g.* from fn_platform_get() g;
end;
$$;
