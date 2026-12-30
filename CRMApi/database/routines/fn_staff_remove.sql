-- Takes away a staff member's access: the account is soft-deleted and every refresh token is revoked.
-- Returns false when the person is not staff of this institute, or is an Admin and p_by_super_admin is false.
-- The last Admin may be removed too: the SuperAdmin stands above them and is never removed here.
select app_drop_routine('fn_staff_remove');

create function fn_staff_remove(p_tenant_id uuid, p_id uuid, p_by_super_admin boolean default true)
returns boolean
language plpgsql
as $$
begin
    perform 1
    from users u
    where u.id = p_id
      and u.tenant_id = p_tenant_id
      and u.deleted_at is null
      and u.role in ('Admin', 'Teacher', 'Counsellor', 'Accounts')
      and (p_by_super_admin or u.role <> 'Admin')
    for update;

    if not found then
        return false;
    end if;

    update users u set deleted_at = now() where u.id = p_id;
    update staff_profiles sp set deleted_at = now() where sp.user_id = p_id;

    update refresh_tokens rt
    set revoked_at = now(), revoked_reason = 'account_removed'
    where rt.user_id = p_id and rt.revoked_at is null;

    return true;
end;
$$;
