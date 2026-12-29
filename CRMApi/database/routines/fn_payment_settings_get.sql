-- The institute's Razorpay keys, as they are stored: the secrets are encrypted bytes. No row when none were saved.
select app_drop_routine('fn_payment_settings_get');

create function fn_payment_settings_get(p_tenant_id uuid)
returns table (
    razorpay_key_id text,
    razorpay_key_secret_enc bytea,
    razorpay_webhook_secret_enc bytea,
    key_version integer,
    is_live boolean,
    enabled boolean,
    updated_at timestamptz)
language sql
stable
as $$
    select s.razorpay_key_id, s.razorpay_key_secret_enc, s.razorpay_webhook_secret_enc, s.key_version, s.is_live, s.enabled, s.updated_at
    from tenant_payment_settings s
    where s.tenant_id = p_tenant_id and s.deleted_at is null
$$;
