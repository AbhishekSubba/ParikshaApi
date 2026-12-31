-- One subject. Returns no row for an unknown id or one of another institute.
select app_drop_routine('fn_subjects_get');

create function fn_subjects_get(p_id uuid)
returns table (id uuid, family text, name text)
language sql
stable
as $$
    select s.id, s.family, s.name
    from subjects s
    where s.id = p_id and s.deleted_at is null
$$;
