-- Saves the institute's Razorpay keys. The secrets arrive already encrypted. A null secret keeps the stored one,
-- so the admin can change the key id or switch payments off without typing the secrets again. Returns false when there is
-- nothing stored yet and a secret is missing.
select app_drop_routine('fn_payment_settings_save');

create function fn_payment_settings_save(
    p_actor_id uuid,
    p_key_id text,
    p_key_secret_enc bytea,
    p_webhook_secret_enc bytea,
    p_key_version integer,
    p_is_live boolean,
    p_enabled boolean)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
begin
    if exists (select 1 from payment_settings s) then
        update payment_settings s
        set razorpay_key_id = p_key_id,
            razorpay_key_secret_enc = coalesce(p_key_secret_enc, s.razorpay_key_secret_enc),
            razorpay_webhook_secret_enc = coalesce(p_webhook_secret_enc, s.razorpay_webhook_secret_enc),
            key_version = case when p_key_secret_enc is not null or p_webhook_secret_enc is not null then p_key_version else s.key_version end,
            is_live = p_is_live,
            enabled = p_enabled,
            updated_by = p_actor_id,
            deleted_at = null;
        return true;
    end if;

    if p_key_secret_enc is null or p_webhook_secret_enc is null then
        return false;
    end if;

    insert into payment_settings (razorpay_key_id, razorpay_key_secret_enc, razorpay_webhook_secret_enc,
                                  key_version, is_live, enabled, updated_by)
    values (p_key_id, p_key_secret_enc, p_webhook_secret_enc, p_key_version, p_is_live, p_enabled, p_actor_id);
    return true;
end;
$$;
