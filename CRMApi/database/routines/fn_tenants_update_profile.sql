-- The institute edits its own profile. Slug, plan and status are not editable here.
-- Returns no row when the institute does not exist.
select app_drop_routine('fn_tenants_update_profile');

create function fn_tenants_update_profile(
    p_tenant_id uuid,
    p_name text,
    p_legal_name text,
    p_logo_url text,
    p_primary_color text,
    p_contact_email text,
    p_contact_phone text,
    p_address_line1 text,
    p_address_line2 text,
    p_city text,
    p_state_code text,
    p_pincode text,
    p_gst_registered boolean,
    p_gstin text,
    p_timezone text,
    p_default_language text)
returns setof tenants
language plpgsql
as $$
begin
    return query
    update tenants t
    set name = p_name,
        legal_name = p_legal_name,
        logo_url = p_logo_url,
        primary_color = p_primary_color,
        contact_email = p_contact_email,
        contact_phone = p_contact_phone,
        address_line1 = p_address_line1,
        address_line2 = p_address_line2,
        city = p_city,
        state_code = p_state_code,
        pincode = p_pincode,
        gst_registered = p_gst_registered,
        gstin = p_gstin,
        timezone = p_timezone,
        default_language = p_default_language
    where t.id = p_tenant_id
      and t.deleted_at is null
    returning t.*;
end;
$$;
