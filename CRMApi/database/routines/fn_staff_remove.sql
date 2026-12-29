-- Takes away a staff member's access: the account is soft-deleted and every refresh token is revoked.
-- Returns false when the person is not staff of this institute.
-- Raises PK001 (last_admin) when this is the last InstituteAdmin.
select app_drop_routine('fn_staff_remove');

create function fn_staff_remove(p_tenant_id uuid, p_id uuid)
returns boolean
language plpgsql
as $$
declare
    v_role text;
begin
    perform pg_advisory_xact_lock(hashtextextended(p_tenant_id::text, 0));

    select u.role into v_role
    from users u
    where u.id = p_id
      and u.tenant_id = p_tenant_id
      and u.deleted_at is null
      and u.role in ('InstituteAdmin', 'Teacher', 'Counsellor', 'Accounts')
    for update;

    if not found then
        return false;
    end if;

    if v_role = 'InstituteAdmin'
       and not exists (select 1
                       from users x
                       where x.tenant_id = p_tenant_id
                         and x.id <> p_id
                         and x.role = 'InstituteAdmin'
                         and x.status <> 'disabled'
                         and x.deleted_at is null) then
        raise exception 'last_admin' using errcode = 'PK001';
    end if;

    update users u set deleted_at = now() where u.id = p_id;
    update staff_profiles sp set deleted_at = now() where sp.user_id = p_id;

    update refresh_tokens rt
    set revoked_at = now(), revoked_reason = 'account_removed'
    where rt.user_id = p_id and rt.revoked_at is null;

    return true;
end;
$$;
