-- 0012 Results: the marks of a submitted attempt, bookmarks, reports about a question, and the audit of a
-- corrected answer key.
--
-- attempt_results is one row for each scored attempt. attempt_section_results and attempt_question_results are
-- its detail. They are written by fn_results_save, which can run again for the same attempt (a corrected answer
-- key rescores it), so the two detail tables allow DELETE.
--
-- Ranks and percentiles are not stored: they change whenever another student submits, so they are worked out
-- when read, from the index on (test_id, score, time_taken_seconds, submitted_at, attempt_id).
--
-- Only an attempt with is_ranked counts for ranks, the leaderboard and the analytics: the FIRST completed attempt
-- of a student on a test. A second sitting is scored and shown to the student, but it does not move anyone.

create table attempt_results (
    attempt_id              uuid            primary key references attempts (id),
    tenant_id               uuid            not null references tenants (id),
    test_id                 uuid            not null references tests (id),
    student_id              uuid            not null references users (id),
    attempt_no              smallint        not null,
    is_ranked               boolean         not null,
    score                   numeric(8,2)    not null,
    max_score               numeric(8,2)    not null,
    -- Marks added by right answers, and marks taken off by wrong ones (a positive number). Gained minus lost is the score.
    marks_gained            numeric(8,2)    not null,
    marks_lost              numeric(8,2)    not null,
    total_questions         smallint        not null,
    attempted               smallint        not null,
    correct                 smallint        not null,
    partial                 smallint        not null,
    wrong                   smallint        not null,
    skipped                 smallint        not null,
    -- Percentage 0 to 100: right answers out of questions attempted.
    accuracy                numeric(5,2)    not null,
    time_taken_seconds      integer         not null,
    submitted_at            timestamptz     not null,
    scored_at               timestamptz     not null,
    -- Set each time a corrected answer key scored this attempt again.
    rescored_at             timestamptz     null,
    created_at              timestamptz     not null default now(),
    updated_at              timestamptz     not null default now(),

    constraint ck_attempt_results_counts check (
        total_questions >= 0 and attempted >= 0 and correct >= 0 and partial >= 0 and wrong >= 0 and skipped >= 0
        and attempted = correct + partial + wrong),
    constraint ck_attempt_results_marks check (marks_gained >= 0 and marks_lost >= 0 and max_score >= 0),
    constraint ck_attempt_results_accuracy check (accuracy between 0 and 100),
    constraint ck_attempt_results_time check (time_taken_seconds >= 0)
);

-- One ranked attempt for each student and test.
create unique index ux_attempt_results_ranked on attempt_results (test_id, student_id) where is_ranked;
-- The leaderboard and every rank read this index: best score first, then the quicker, then the earlier.
create index ix_attempt_results_board
    on attempt_results (test_id, score desc, time_taken_seconds, submitted_at, attempt_id) where is_ranked;
create index ix_attempt_results_student on attempt_results (student_id, submitted_at desc);
create index ix_attempt_results_tenant_id on attempt_results (tenant_id);

create trigger trg_attempt_results_updated_at
    before update on attempt_results
    for each row execute function trg_set_updated_at();

alter table attempt_results enable row level security;
alter table attempt_results force row level security;

create policy attempt_results_tenant_isolation on attempt_results
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on attempt_results to pariksha_app;

create table attempt_section_results (
    attempt_id          uuid            not null references attempts (id),
    section_id          uuid            not null references test_sections (id),
    tenant_id           uuid            not null references tenants (id),
    score               numeric(8,2)    not null,
    max_score           numeric(8,2)    not null,
    correct             smallint        not null,
    partial             smallint        not null,
    wrong               smallint        not null,
    skipped             smallint        not null,
    time_seconds        integer         not null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    primary key (attempt_id, section_id),
    constraint ck_attempt_section_results_time check (time_seconds >= 0)
);

create index ix_attempt_section_results_section on attempt_section_results (section_id);
create index ix_attempt_section_results_tenant_id on attempt_section_results (tenant_id);

create trigger trg_attempt_section_results_updated_at
    before update on attempt_section_results
    for each row execute function trg_set_updated_at();

alter table attempt_section_results enable row level security;
alter table attempt_section_results force row level security;

create policy attempt_section_results_tenant_isolation on attempt_section_results
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update, delete on attempt_section_results to pariksha_app;

create table attempt_question_results (
    attempt_id          uuid            not null references attempts (id),
    question_id         uuid            not null references questions (id),
    tenant_id           uuid            not null references tenants (id),
    -- Repeated from the attempt so the analytics can group by test without a join.
    test_id             uuid            not null references tests (id),
    section_id          uuid            not null references test_sections (id),
    outcome             text            not null,
    -- Marks this question gave: positive, negative or zero.
    marks               numeric(6,2)    not null,
    -- False for an answer past the limit of "answer any N" in its section. It gave no marks.
    counted             boolean         not null default true,
    time_seconds        integer         not null default 0,
    -- What the student chose, in the QUESTION'S OWN letters (the shown letters mapped back through the paper seed).
    selected_keys       text[]          not null default '{}',
    numeric_text        text            not null default '',
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    primary key (attempt_id, question_id),
    constraint ck_attempt_question_results_outcome check (outcome in ('correct', 'partial', 'wrong', 'skipped')),
    constraint ck_attempt_question_results_time check (time_seconds >= 0)
);

-- The analytics ask how one question went across a test.
create index ix_attempt_question_results_question on attempt_question_results (test_id, question_id);
create index ix_attempt_question_results_question_id on attempt_question_results (question_id);
create index ix_attempt_question_results_section on attempt_question_results (section_id);
create index ix_attempt_question_results_tenant_id on attempt_question_results (tenant_id);

create trigger trg_attempt_question_results_updated_at
    before update on attempt_question_results
    for each row execute function trg_set_updated_at();

alter table attempt_question_results enable row level security;
alter table attempt_question_results force row level security;

create policy attempt_question_results_tenant_isolation on attempt_question_results
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update, delete on attempt_question_results to pariksha_app;

-- Questions a student saved while reviewing a result. Removing one sets deleted_at.
create table bookmarks (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    student_id          uuid            not null references users (id),
    attempt_id          uuid            not null references attempts (id),
    question_id         uuid            not null references questions (id),
    -- The question's number in the paper this student saw, for "Full Test 07 · Q14".
    question_number     smallint        not null default 0,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null
);

-- Saving the same question twice gives the same bookmark.
create unique index ux_bookmarks_student_question on bookmarks (student_id, question_id) where deleted_at is null;
create index ix_bookmarks_student on bookmarks (student_id, created_at desc) where deleted_at is null;
create index ix_bookmarks_attempt_id on bookmarks (attempt_id);
create index ix_bookmarks_question_id on bookmarks (question_id);
create index ix_bookmarks_tenant_id on bookmarks (tenant_id);

create trigger trg_bookmarks_updated_at
    before update on bookmarks
    for each row execute function trg_set_updated_at();

alter table bookmarks enable row level security;
alter table bookmarks force row level security;

create policy bookmarks_tenant_isolation on bookmarks
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on bookmarks to pariksha_app;

-- "This question or its solution looks wrong", sent from a result. The teacher team reads these.
create table question_issues (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    attempt_id          uuid            not null references attempts (id),
    test_id             uuid            not null references tests (id),
    question_id         uuid            not null references questions (id),
    student_id          uuid            not null references users (id),
    category            text            not null,
    note                text            not null,
    status              text            not null default 'open',
    resolved_by         uuid            null references users (id),
    resolved_at         timestamptz     null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_question_issues_category check (category in ('wrong-key', 'wrong-solution', 'unclear', 'typo', 'other')),
    constraint ck_question_issues_note check (length(btrim(note)) between 10 and 1000),
    constraint ck_question_issues_status check (status in ('open', 'resolved')),
    constraint ck_question_issues_resolved check ((status = 'resolved') = (resolved_at is not null))
);

-- A student reporting the same problem twice is one report.
create unique index ux_question_issues_open on question_issues (student_id, question_id, category) where status = 'open';
create index ix_question_issues_list on question_issues (tenant_id, status, created_at desc);
create index ix_question_issues_question on question_issues (question_id);
create index ix_question_issues_attempt_id on question_issues (attempt_id);
create index ix_question_issues_test_id on question_issues (test_id);
create index ix_question_issues_student_id on question_issues (student_id);
create index ix_question_issues_resolved_by on question_issues (resolved_by) where resolved_by is not null;

create trigger trg_question_issues_updated_at
    before update on question_issues
    for each row execute function trg_set_updated_at();

alter table question_issues enable row level security;
alter table question_issues force row level security;

create policy question_issues_tenant_isolation on question_issues
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on question_issues to pariksha_app;

-- Every time an admin corrected the answer key of a question that students had already answered.
-- A row is never changed or removed, except that rescored_attempts is filled in when the rescoring finishes.
create table question_key_corrections (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    question_id         uuid            not null references questions (id),
    corrected_by        uuid            not null references users (id),
    reason              text            not null,
    old_correct_keys    text[]          not null default '{}',
    new_correct_keys    text[]          not null default '{}',
    old_numeric_answer  double precision null,
    new_numeric_answer  double precision null,
    old_numeric_tolerance double precision null,
    new_numeric_tolerance double precision null,
    -- How many attempts had to be scored again, and how many have been.
    attempts_to_rescore integer         not null default 0,
    rescored_attempts   integer         not null default 0,
    finished_at         timestamptz     null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_question_key_corrections_reason check (length(btrim(reason)) between 10 and 500)
);

create index ix_question_key_corrections_question on question_key_corrections (question_id, created_at desc);
create index ix_question_key_corrections_tenant_id on question_key_corrections (tenant_id, created_at desc);
create index ix_question_key_corrections_by on question_key_corrections (corrected_by);

create trigger trg_question_key_corrections_updated_at
    before update on question_key_corrections
    for each row execute function trg_set_updated_at();

alter table question_key_corrections enable row level security;
alter table question_key_corrections force row level security;

create policy question_key_corrections_tenant_isolation on question_key_corrections
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on question_key_corrections to pariksha_app;

-- What a student chose on the profile screen. The language is users.preferred_language.
alter table student_profiles
    add column whatsapp_reminders       boolean not null default true,
    add column show_name_on_leaderboard boolean not null default true,
    add column weekly_email             boolean not null default false;

-- "My city" on the leaderboard compares cities without regard to case or spaces.
create index ix_student_profiles_city on student_profiles (tenant_id, lower(btrim(city))) where city is not null;
