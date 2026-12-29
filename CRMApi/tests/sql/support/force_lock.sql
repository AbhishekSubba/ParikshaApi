create or replace function fn_question_is_locked(p_question_id uuid) returns boolean language sql stable as $$ select p_question_id = '00000000-0000-7000-8000-000000000101'::uuid $$;
