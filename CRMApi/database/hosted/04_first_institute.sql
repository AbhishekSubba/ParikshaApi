-- Pariksha: create the FIRST institute and its admin on a new database (hosted or not).
--
-- Why this file exists: institutes are normally created by the platform SuperAdmin through the API (POST /api/v1/platform/tenants).
-- The React app has no screen for that yet, so on a new deployment this file does the same thing, with the same stored function
-- (fn_tenants_create) the API calls. The institute gets its default exams, subjects and topics, and one InstituteAdmin who is
-- "invited": they become active the first time they sign in with Google using this email.
--
-- Run it ONCE per institute, as pariksha_migrator, connected to the pariksha database, after steps 1 to 3.
-- Edit the values in the block below first. The file refuses to run while a CHANGE_ME is left in.
--
--   slug         the institute's short name in lower case: letters, digits and hyphens, 3 to 40 characters (for example "sharma-classes").
--                The React app sends it in the X-Tenant header (VITE_TENANT_SLUG when the app is built).
--   admin email  the Google account the institute's admin will sign in with. One email can belong to only one account, so it must be
--                a different one from Seed__SuperAdminEmail.
--   state code   the two-digit GST state code (27 = Maharashtra, 29 = Karnataka, 07 = Delhi ...). It is text: keep the leading zero.
--
-- Do not commit the file with real details in it.

do $$
declare
    v_slug           constant text := 'CHANGE_ME';
    v_name           constant text := 'CHANGE_ME';
    v_legal_name     constant text := 'CHANGE_ME';
    v_admin_name     constant text := 'CHANGE_ME';
    v_admin_email    constant text := 'CHANGE_ME';
    v_contact_email  constant text := 'CHANGE_ME';
    v_address_line1  constant text := 'CHANGE_ME';
    v_city           constant text := 'CHANGE_ME';
    v_state_code     constant text := 'CHANGE_ME';
    v_pincode        constant text := 'CHANGE_ME';
    v_plan           constant text := 'starter';
    -- Written in two pieces on purpose, so that replacing every CHANGE_ME in this file does not change what the check looks for.
    v_placeholder    constant text := 'CHANGE' || '_ME';

    v_email          text;
    v_local          text;
    v_domain         text;
    v_key            text;
    v_tenant_id      uuid := gen_random_uuid();
begin
    if v_placeholder in (v_slug, v_name, v_legal_name, v_admin_name, v_admin_email, v_contact_email, v_address_line1, v_city, v_state_code, v_pincode) then
        raise exception 'Replace every CHANGE_ME at the top of 04_first_institute.sql with the institute''s own details, then run it again.';
    end if;

    -- The same rule as the API (EmailNormalizer): trimmed and lower case. For Gmail the key also drops the dots and the +tag.
    v_email := lower(btrim(v_admin_email));
    if v_email !~ '^[^@ ]+@[^@ ]+$' then
        raise exception 'The admin email "%" is not a valid email address.', v_admin_email;
    end if;

    v_local := substr(v_email, 1, length(v_email) - length(split_part(v_email, '@', 2)) - 1);
    v_domain := split_part(v_email, '@', 2);
    if v_domain in ('gmail.com', 'googlemail.com') then
        v_local := replace(split_part(v_local, '+', 1), '.', '');
        v_domain := 'gmail.com';
        if v_local = '' then
            raise exception 'The admin email "%" is not a valid Gmail address.', v_admin_email;
        end if;
    end if;
    v_key := v_local || '@' || v_domain;

    -- A platform call, like the API's own (DbScope.Platform). It lasts for this transaction only.
    perform set_config('app.platform', 'on', true);

    perform 1 from fn_tenants_create(
        p_id => v_tenant_id,
        p_slug => v_slug,
        p_name => v_name,
        p_legal_name => v_legal_name,
        p_status => 'active',
        p_plan => v_plan,
        p_contact_email => lower(btrim(v_contact_email)),
        p_contact_phone => null,
        p_address_line1 => v_address_line1,
        p_address_line2 => null,
        p_city => v_city,
        p_state_code => v_state_code,
        p_pincode => v_pincode,
        p_gst_registered => false,
        p_gstin => null,
        p_trial_ends_at => null,
        p_admin_user_id => gen_random_uuid(),
        p_admin_email => v_email,
        p_admin_email_key => v_key,
        p_admin_name => v_admin_name);

    raise notice 'Created the institute "%" (slug %). Its admin % can now sign in with Google.', v_name, lower(v_slug), v_email;
exception
    when unique_violation then
        raise exception 'That slug or admin email is already in use. Slugs and emails are unique across the platform (the file names the clashing constraint below).' using detail = sqlerrm;
end
$$;
