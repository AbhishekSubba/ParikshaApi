-- True when the answer key of a question may no longer change, because an attempt exists on a test that
-- contains it. Two triggers on questions and question_options call this. Keep the signature.
--
-- Any attempt counts, running or submitted, and so does a test that has since been archived: the results
-- of those attempts still rest on the key.
--
-- The one way past the lock is fn_questions_correct_key (Module 5), which fixes a wrong key on purpose, leaves an
-- audit row and scores the attempts again. It switches app.key_correction on for its own transaction only.
select app_drop_routine('fn_question_is_locked');

create function fn_question_is_locked(p_question_id uuid)
returns boolean
language plpgsql
stable
as $$
begin
    if coalesce(current_setting('app.key_correction', true), '') = 'on' then
        return false;
    end if;

    return exists (select 1
                   from test_questions tq
                   join attempts a on a.test_id = tq.test_id
                   where tq.question_id = p_question_id);
end;
$$;
