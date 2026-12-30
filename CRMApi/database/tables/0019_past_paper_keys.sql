-- 0019 Keys of earlier papers: more than one accepted answer, questions that give everyone the marks, and the year of a paper.
--
-- On an existing database run ONLY this file (as pariksha_migrator), then 03_routines.sql. It adds columns with defaults, so every
-- question, test and result stays as it is.

set app.platform = 'on';

-- ------------------------------------------------------------ Questions
-- alternate_answers holds the answers accepted besides the main one: [{"keys":["A","C"]}] for a question with options,
-- [{"answer":0.5,"tolerance":0}] for a numerical one. marks_to_all is for a question the exam dropped: everyone gets its full marks.
-- Both are part of the answer key. They never go to a student before the result is released.
alter table questions add column alternate_answers jsonb not null default '[]'::jsonb;
alter table questions add column marks_to_all boolean not null default false;
alter table questions add constraint ck_questions_alternate_answers
    check (jsonb_typeof(alternate_answers) = 'array' and jsonb_array_length(alternate_answers) <= 5);

-- The answer key of a locked question cannot change. The same guard as in 0008, with the two new columns.
create or replace function trg_questions_guard_key()
returns trigger
language plpgsql
as $$
begin
    if (new.type, new.default_marks, new.default_negative, new.numeric_answer, new.numeric_tolerance, new.alternate_answers, new.marks_to_all)
       is distinct from
       (old.type, old.default_marks, old.default_negative, old.numeric_answer, old.numeric_tolerance, old.alternate_answers, old.marks_to_all)
       and fn_question_is_locked(old.id) then
        raise exception 'question_locked' using errcode = 'PK010';
    end if;
    return new;
end;
$$;

-- What a correction changed is written down in full.
alter table question_key_corrections add column old_alternate_answers jsonb not null default '[]'::jsonb;
alter table question_key_corrections add column new_alternate_answers jsonb not null default '[]'::jsonb;
alter table question_key_corrections add column old_marks_to_all boolean not null default false;
alter table question_key_corrections add column new_marks_to_all boolean not null default false;

-- ------------------------------------------------------------ Tests
-- The year and the paper a previous-year test was made from. Empty for any other test.
alter table tests add column exam_year smallint null;
alter table tests add column paper_no smallint null;
alter table tests add constraint ck_tests_exam_year check (exam_year is null or exam_year between 1950 and 2100);
alter table tests add constraint ck_tests_paper_no check (paper_no is null or (paper_no between 1 and 9 and exam_year is not null));

create index ix_tests_exam_year on tests (tenant_id, exam_year) where deleted_at is null and exam_year is not null;
