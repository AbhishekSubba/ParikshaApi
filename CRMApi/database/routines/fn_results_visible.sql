-- Whether the results of a test may be shown to its students. p_status is the effective status of the test.
--   immediate     as soon as the student has submitted
--   after_window  once the test has closed, so nobody learns the answers while others are still sitting it
--   manual        once an admin has released them (tests.results_published_at)
select app_drop_routine('fn_results_visible');

create function fn_results_visible(p_policy text, p_published_at timestamptz, p_status text)
returns boolean
language sql
immutable
as $$
    select case p_policy
        when 'immediate' then true
        when 'after_window' then p_status in ('closed', 'archived')
        when 'manual' then p_published_at is not null
        else false
    end
$$;
