-- The SuperAdmin deletes one thing. Nothing is erased: deleted_at is set, and fn_platform_restore brings it back.
--   people     the person can no longer sign in, and a student leaves their batch. A SuperAdmin is never deleted here (protected).
--   series     its tests go with it, and come back with it
--   batches    its students leave the batch
--   questions  a question stays in the tests that already use it, so results do not change
-- Payments, receipts, attempts and the audit log have no delete: they are records.
-- Returns ok | not_found | protected | unknown_kind
select app_drop_routine('fn_platform_delete');

create function fn_platform_delete(p_tenant_id uuid, p_kind text, p_id uuid, p_now timestamptz)
returns text
language plpgsql
as $$
declare
    v_role text;
    v_count integer;
    v_today date := (p_now at time zone 'Asia/Kolkata')::date;
begin
    if p_kind = 'people' then
        select u.role into v_role from users u
        where u.id = p_id and u.tenant_id = p_tenant_id and u.deleted_at is null and u.role <> 'Guest'
        for update;
        if not found then
            return 'not_found';
        end if;
        if v_role = 'SuperAdmin' then
            return 'protected';
        end if;

        update users set deleted_at = p_now where id = p_id;
        update staff_profiles set deleted_at = p_now where user_id = p_id and deleted_at is null;
        update student_profiles set deleted_at = p_now where user_id = p_id and deleted_at is null;
        update batch_students set left_on = greatest(v_today, joined_on) where student_id = p_id and left_on is null;
        update refresh_tokens set revoked_at = p_now, revoked_reason = 'account_removed' where user_id = p_id and revoked_at is null;
        return 'ok';
    elsif p_kind = 'tests' then
        update tests set deleted_at = p_now where id = p_id and tenant_id = p_tenant_id and deleted_at is null;
    elsif p_kind = 'series' then
        update test_series set deleted_at = p_now where id = p_id and tenant_id = p_tenant_id and deleted_at is null;
        get diagnostics v_count = row_count;
        if v_count > 0 then
            update tests set deleted_at = p_now where series_id = p_id and tenant_id = p_tenant_id and deleted_at is null;
        end if;
        return case when v_count > 0 then 'ok' else 'not_found' end;
    elsif p_kind = 'questions' then
        update questions set deleted_at = p_now where id = p_id and tenant_id = p_tenant_id and deleted_at is null;
    elsif p_kind = 'batches' then
        update batches set deleted_at = p_now where id = p_id and tenant_id = p_tenant_id and deleted_at is null;
        get diagnostics v_count = row_count;
        if v_count > 0 then
            update batch_students set left_on = greatest(v_today, joined_on) where batch_id = p_id and left_on is null;
        end if;
        return case when v_count > 0 then 'ok' else 'not_found' end;
    elsif p_kind = 'leads' then
        update leads set deleted_at = p_now where id = p_id and tenant_id = p_tenant_id and deleted_at is null;
    elsif p_kind = 'coupons' then
        update series_coupons set deleted_at = p_now where id = p_id and tenant_id = p_tenant_id and deleted_at is null;
    else
        return 'unknown_kind';
    end if;

    get diagnostics v_count = row_count;
    return case when v_count > 0 then 'ok' else 'not_found' end;
end;
$$;
