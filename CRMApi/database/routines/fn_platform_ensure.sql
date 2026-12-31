-- Makes the platform row when there is none, with its default subjects and topics, and returns it. Calling it again changes nothing.
-- Platform call, made when the API starts.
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
returns setof platform_profile
language plpgsql
as $$
begin
    -- Two API servers that start together must not make two platforms.
    perform pg_advisory_xact_lock(hashtextextended('pariksha-platform', 0));

    if not exists (select 1 from platform_profile) then
        insert into platform_profile (id, slug, name, legal_name, contact_email, address_line1, city, state_code, pincode)
        values (p_id, lower(p_slug), p_name, p_legal_name, p_contact_email, p_address_line1, p_city, p_state_code, p_pincode);

        call sp_taxonomy_seed_defaults();
    end if;

    return query select g.* from fn_platform_get() g;
end;
$$;
