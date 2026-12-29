-- 0011 Attempts: a student sitting a test.
--
-- attempts is one sitting. attempt_answers is what the student has answered so far, saved while the test
-- runs. attempt_events is a small log (started, tab switch, submitted) that the result review reads.
--
-- Answers are stored in the keys the STUDENT SAW. When a test shuffles its options, the student sees A, B,
-- C, D in a shuffled order. The real key behind each shown key follows from attempts.paper_seed, so Module 5
-- maps a shown key back to the real one before it marks the answer.

create table attempts (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    test_id             uuid            not null references tests (id),
    student_id          uuid            not null references users (id),
    -- 1 for the first sitting of this test by this student, 2 for the next, and so on.
    attempt_no          smallint        not null default 1,
    language            text            not null default 'en',
    status              text            not null default 'in_progress',
    started_at          timestamptz     not null,
    -- When the clock runs out: started_at + the duration, or the close of the window if the test ends there.
    deadline_at         timestamptz     not null,
    submitted_at        timestamptz     null,
    -- student: the student pressed Submit. timeout: the clock ran out. tab-limit: too many tab switches.
    submit_reason       text            null,
    tab_switch_count    integer         not null default 0,
    last_saved_at       timestamptz     null,
    -- Seeds the order of the questions and options, so the same paper comes back after a reload.
    paper_seed          bigint          not null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_attempts_status check (status in ('in_progress', 'submitted')),
    constraint ck_attempts_language check (language in ('en', 'hi')),
    constraint ck_attempts_reason check (submit_reason is null or submit_reason in ('student', 'timeout', 'tab-limit')),
    constraint ck_attempts_submitted check ((status = 'submitted') = (submitted_at is not null)),
    constraint ck_attempts_reason_submitted check (submit_reason is null or status = 'submitted'),
    constraint ck_attempts_deadline check (deadline_at > started_at),
    constraint ck_attempts_no check (attempt_no between 1 and 20),
    constraint ck_attempts_tabs check (tab_switch_count >= 0),
    constraint uq_attempts_no unique (test_id, student_id, attempt_no)
);

-- A student has at most one sitting running per test.
create unique index ux_attempts_running on attempts (test_id, student_id) where status = 'in_progress';
create index ix_attempts_student on attempts (student_id, test_id);
create index ix_attempts_tenant_id on attempts (tenant_id);
-- The sweep looks for sittings whose clock has run out.
create index ix_attempts_deadline on attempts (deadline_at) where status = 'in_progress';

create trigger trg_attempts_updated_at
    before update on attempts
    for each row execute function trg_set_updated_at();

alter table attempts enable row level security;
alter table attempts force row level security;

create policy attempts_tenant_isolation on attempts
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

-- A sitting is never deleted: results and the answer-key lock depend on it.
grant select, insert, update on attempts to pariksha_app;

create table attempt_answers (
    attempt_id          uuid            not null references attempts (id),
    question_id         uuid            not null references questions (id),
    tenant_id           uuid            not null references tenants (id),
    -- Keys as shown to the student (A to F). Empty when nothing is chosen.
    selected_keys       text[]          not null default '{}',
    -- What was typed for a numerical question. Kept as text so "2.50" stays as typed.
    numeric_text        text            not null default '',
    -- The question palette status the student's screen showed.
    status              text            not null default 'not-visited',
    time_spent_seconds  integer         not null default 0,
    -- The browser numbers its saves. When two saves arrive out of order, the higher number wins.
    client_seq          bigint          null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    primary key (attempt_id, question_id),
    constraint ck_attempt_answers_status check (status in ('not-visited', 'not-answered', 'answered', 'marked', 'answered-marked')),
    constraint ck_attempt_answers_keys check (selected_keys <@ array['A', 'B', 'C', 'D', 'E', 'F']::text[] and cardinality(selected_keys) <= 6),
    constraint ck_attempt_answers_numeric check (length(numeric_text) <= 40),
    constraint ck_attempt_answers_time check (time_spent_seconds between 0 and 86400)
);

create index ix_attempt_answers_question_id on attempt_answers (question_id);
create index ix_attempt_answers_tenant_id on attempt_answers (tenant_id);

create trigger trg_attempt_answers_updated_at
    before update on attempt_answers
    for each row execute function trg_set_updated_at();

-- The answers of a submitted sitting are the evidence the result rests on. They never change.
create function trg_attempt_answers_guard()
returns trigger
language plpgsql
as $$
begin
    if exists (select 1 from attempts a where a.id = new.attempt_id and a.status = 'submitted') then
        raise exception 'attempt_submitted' using errcode = 'PK030';
    end if;
    return new;
end;
$$;

create trigger trg_attempt_answers_guard
    before insert or update on attempt_answers
    for each row execute function trg_attempt_answers_guard();

alter table attempt_answers enable row level security;
alter table attempt_answers force row level security;

create policy attempt_answers_tenant_isolation on attempt_answers
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on attempt_answers to pariksha_app;

create table attempt_events (
    id                  bigint          generated always as identity primary key,
    attempt_id          uuid            not null references attempts (id),
    tenant_id           uuid            not null references tenants (id),
    kind                text            not null,
    detail              jsonb           not null default '{}',
    created_at          timestamptz     not null default now(),

    constraint ck_attempt_events_kind check (kind in ('started', 'resumed', 'tab_switch', 'submitted'))
);

create index ix_attempt_events_attempt on attempt_events (attempt_id, id);
create index ix_attempt_events_tenant_id on attempt_events (tenant_id);

alter table attempt_events enable row level security;
alter table attempt_events force row level security;

create policy attempt_events_tenant_isolation on attempt_events
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

-- A log: rows are added and read, never changed.
grant select, insert on attempt_events to pariksha_app;
