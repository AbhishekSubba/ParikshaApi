-- True when the only account of this person was deleted. Signing in must not quietly give them a new one: the SuperAdmin removed them, and
-- the SuperAdmin can bring them back. Platform call: nobody is signed in yet.
select app_drop_routine('fn_auth_was_removed');

create function fn_auth_was_removed(p_email_key text, p_google_subject text)
returns boolean
language sql
stable
as $$
    select exists (
        select 1
        from users u
        where u.deleted_at is not null
          and (u.email_key = p_email_key or (p_google_subject is not null and u.google_subject = p_google_subject)))
$$;
