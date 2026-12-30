-- Brings back one thing fn_platform_delete deleted. A series comes back with the tests that were deleted together with it.
-- A person can sign in again. A student or a batch comes back without the batch membership, which has to be given again.
-- Returns ok | not_found | conflict (something in use now has the same email, name, phone or code) | unknown_kind
select app_drop_routine('fn_platform_restore');

create function fn_platform_restore(p_tenant_id uuid, p_kind text, p_id uuid)
returns text
language plpgsql
as $$
declare
    v_at timestamptz;
    v_count integer;
begin
    if p_kind = 'people' then
        select u.deleted_at into v_at from users u
        where u.id = p_id and u.tenant_id = p_tenant_id and u.deleted_at is not null and u.role <> 'Guest';
        if not found then
            return 'not_found';
        end if;
        update users set deleted_at = null where id = p_id;
        update staff_profiles set deleted_at = null where user_id = p_id;
        update student_profiles set deleted_at = null where user_id = p_id;
        return 'ok';
    elsif p_kind = 'tests' then
        update tests set deleted_at = null where id = p_id and tenant_id = p_tenant_id and deleted_at is not null;
    elsif p_kind = 'series' then
        select s.deleted_at into v_at from test_series s where s.id = p_id and s.tenant_id = p_tenant_id and s.deleted_at is not null;
        if not found then
            return 'not_found';
        end if;
        update test_series set deleted_at = null where id = p_id;
        update tests set deleted_at = null where series_id = p_id and tenant_id = p_tenant_id and deleted_at = v_at;
        return 'ok';
    elsif p_kind = 'questions' then
        update questions set deleted_at = null where id = p_id and tenant_id = p_tenant_id and deleted_at is not null;
    elsif p_kind = 'batches' then
        update batches set deleted_at = null where id = p_id and tenant_id = p_tenant_id and deleted_at is not null;
    elsif p_kind = 'leads' then
        update leads set deleted_at = null where id = p_id and tenant_id = p_tenant_id and deleted_at is not null;
    elsif p_kind = 'coupons' then
        update series_coupons set deleted_at = null where id = p_id and tenant_id = p_tenant_id and deleted_at is not null;
    else
        return 'unknown_kind';
    end if;

    get diagnostics v_count = row_count;
    return case when v_count > 0 then 'ok' else 'not_found' end;
exception when unique_violation then
    return 'conflict';
end;
$$;
