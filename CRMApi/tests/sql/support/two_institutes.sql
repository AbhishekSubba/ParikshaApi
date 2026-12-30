-- FOR THE TESTS ONLY. The application has one platform (fn_platform_ensure) and no way to make a second one. The tests still make two, to
-- prove that row-level security keeps rows apart. Creates an institute and its first Admin in one transaction.
-- A duplicate slug raises unique_violation (constraint ux_tenants_slug).
-- A duplicate admin email raises unique_violation (constraint ux_users_email_key).
select app_drop_routine('fn_tenants_create');

create function fn_tenants_create(
    p_id uuid,
    p_slug text,
    p_name text,
    p_legal_name text,
    p_status text,
    p_plan text,
    p_contact_email text,
    p_contact_phone text,
    p_address_line1 text,
    p_address_line2 text,
    p_city text,
    p_state_code text,
    p_pincode text,
    p_gst_registered boolean,
    p_gstin text,
    p_trial_ends_at timestamptz,
    p_admin_user_id uuid,
    p_admin_email text,
    p_admin_email_key text,
    p_admin_name text)
returns setof tenants
language plpgsql
as $$
begin
    insert into tenants (id, slug, name, legal_name, status, plan, contact_email, contact_phone,
                         address_line1, address_line2, city, state_code, pincode,
                         gst_registered, gstin, trial_ends_at)
    values (p_id, lower(p_slug), p_name, p_legal_name, p_status, p_plan, p_contact_email, p_contact_phone,
            p_address_line1, p_address_line2, p_city, p_state_code, p_pincode,
            p_gst_registered, p_gstin, p_trial_ends_at);

    insert into users (id, tenant_id, email, email_key, full_name, role, status)
    values (p_admin_user_id, p_id, p_admin_email, p_admin_email_key, p_admin_name, 'Admin', 'invited');

    insert into staff_profiles (user_id, tenant_id, area)
    values (p_admin_user_id, p_id, 'Whole institute');

    call sp_taxonomy_seed_defaults(p_id);

    return query select t.* from tenants t where t.id = p_id;
end;
$$;
