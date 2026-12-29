-- How many tests contain this question. The question bank shows it in the "Used" column.
-- Written in plpgsql so it is not checked until it runs.
select app_drop_routine('fn_question_used_in_tests');

create function fn_question_used_in_tests(p_question_id uuid)
returns integer
language plpgsql
stable
as $$
begin
    return (select count(*)::integer
            from test_questions tq
            join tests t on t.id = tq.test_id
            where tq.question_id = p_question_id
              and t.deleted_at is null);
end;
$$;
