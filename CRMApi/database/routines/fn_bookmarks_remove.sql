-- Removes a bookmark. Removing one that is gone is not an error. Returns how many were removed.
select app_drop_routine('fn_bookmarks_remove');

create function fn_bookmarks_remove(p_tenant_id uuid, p_student_id uuid, p_id uuid)
returns integer
language plpgsql
as $$
declare
    v_count integer;
begin
    update bookmarks b
    set deleted_at = now()
    where b.id = p_id
      and b.tenant_id = p_tenant_id
      and b.student_id = p_student_id
      and b.deleted_at is null;

    get diagnostics v_count = row_count;
    return v_count;
end;
$$;
