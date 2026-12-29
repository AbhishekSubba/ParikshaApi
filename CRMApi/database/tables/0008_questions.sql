-- 0008 Questions: the bank. A question has its text, its options and its answer key.
--
-- The answer key (type, marks, correct options, numeric answer) is locked once any attempt exists on a
-- test that contains the question, so old results never change. To change it the service copies the
-- question. Two triggers below are the last line of defence: they refuse a key change when
-- fn_question_is_locked(id) says the question is locked. That function is a routine, so later modules
-- redefine it as the tables it needs appear.

create table passages (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    title               text            not null default '',
    body_html           text            not null default '',
    created_by          uuid            null references users (id),
    updated_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null
);

create index ix_passages_tenant_id on passages (tenant_id);
create index ix_passages_created_by on passages (created_by) where created_by is not null;
create index ix_passages_updated_by on passages (updated_by) where updated_by is not null;

create trigger trg_passages_updated_at
    before update on passages
    for each row execute function trg_set_updated_at();

alter table passages enable row level security;
alter table passages force row level security;

create policy passages_tenant_isolation on passages
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on passages to pariksha_app;

create table questions (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    -- Shown as Q-<number>. Global, so the numbers have gaps inside one institute.
    question_no         bigint          generated always as identity,
    family              text            not null,
    subject_id          uuid            not null,
    topic_id            uuid            not null,
    type                text            not null,
    difficulty          text            not null,
    stem_html           text            not null default '',
    -- The stem without tags, for the list preview, search and the duplicate check.
    stem_text           text            not null default '',
    -- SHA-256 (hex) of the lower-cased stem_text with spaces squeezed. Empty when the stem is blank.
    stem_hash           text            not null default '',
    solution_html       text            not null default '',
    default_marks       numeric(6,2)    not null,
    -- Marks lost for a wrong answer, written as a positive number.
    default_negative    numeric(6,2)    not null default 0,
    numeric_answer      double precision null,
    numeric_tolerance   double precision null,
    passage_id          uuid            null references passages (id),
    figure_url          text            null,
    figure_alt          text            null,
    figure_caption      text            null,
    status              text            not null default 'draft',
    -- The question this one was copied from: a duplicate, or the replacement for a locked question.
    copied_from_id      uuid            null references questions (id),
    search_vector       tsvector        generated always as (to_tsvector('simple', stem_text)) stored,
    created_by          uuid            null references users (id),
    updated_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_questions_family check (family in ('jee', 'neet', 'upsc', 'ssc', 'banking')),
    constraint ck_questions_type check (type in ('single', 'multiple', 'numerical', 'passage')),
    constraint ck_questions_difficulty check (difficulty in ('easy', 'medium', 'hard')),
    constraint ck_questions_status check (status in ('draft', 'published', 'archived')),
    constraint ck_questions_marks check (default_marks > 0 and default_marks <= 100 and default_negative >= 0 and default_negative <= 100),
    -- Only a numerical question has a numeric answer. A draft may still be missing it.
    constraint ck_questions_numeric_type check (type = 'numerical' or (numeric_answer is null and numeric_tolerance is null)),
    constraint ck_questions_numeric_value check (
        (numeric_answer is null or abs(numeric_answer) < 1e300)
        and (numeric_tolerance is null or (numeric_tolerance >= 0 and numeric_tolerance < 1e300))),
    constraint ck_questions_numeric_published check (status <> 'published' or type <> 'numerical' or numeric_answer is not null),
    constraint ck_questions_passage check ((type = 'passage') = (passage_id is not null)),
    constraint ck_questions_figure check (
        (figure_url is null and figure_alt is null and figure_caption is null)
        or (figure_url ~ '^https://' and length(btrim(coalesce(figure_alt, ''))) > 0)),
    constraint ck_questions_published_stem check (status <> 'published' or stem_text <> ''),
    constraint fk_questions_subject foreign key (subject_id, family) references subjects (id, family),
    constraint fk_questions_topic foreign key (topic_id, subject_id) references topics (id, subject_id)
);

create unique index ux_questions_question_no on questions (tenant_id, question_no);
create index ix_questions_bank on questions (tenant_id, subject_id, topic_id, status) where deleted_at is null;
create index ix_questions_recent on questions (tenant_id, status, updated_at desc, id) where deleted_at is null;
create index ix_questions_stem_hash on questions (tenant_id, stem_hash) where deleted_at is null and stem_hash <> '';
create index ix_questions_search on questions using gin (search_vector);
create index ix_questions_subject_topic on questions (subject_id, topic_id);
create index ix_questions_topic_id on questions (topic_id);
create index ix_questions_passage_id on questions (passage_id) where passage_id is not null;
create index ix_questions_copied_from_id on questions (copied_from_id) where copied_from_id is not null;
create index ix_questions_created_by on questions (created_by) where created_by is not null;
create index ix_questions_updated_by on questions (updated_by) where updated_by is not null;

create trigger trg_questions_updated_at
    before update on questions
    for each row execute function trg_set_updated_at();

alter table questions enable row level security;
alter table questions force row level security;

create policy questions_tenant_isolation on questions
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on questions to pariksha_app;

create table question_options (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    question_id         uuid            not null references questions (id),
    option_key          char(1)         not null,
    body_html           text            not null default '',
    is_correct          boolean         not null default false,
    display_order       smallint        not null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint ck_question_options_key check (option_key in ('A', 'B', 'C', 'D', 'E', 'F')),
    constraint uq_question_options_key unique (question_id, option_key)
);

create index ix_question_options_tenant_id on question_options (tenant_id);

create trigger trg_question_options_updated_at
    before update on question_options
    for each row execute function trg_set_updated_at();

alter table question_options enable row level security;
alter table question_options force row level security;

create policy question_options_tenant_isolation on question_options
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

-- Options are replaced together with their question, so this table allows DELETE.
grant select, insert, update, delete on question_options to pariksha_app;

-- The answer key of a locked question cannot change.
create function trg_questions_guard_key()
returns trigger
language plpgsql
as $$
begin
    if (new.type, new.default_marks, new.default_negative, new.numeric_answer, new.numeric_tolerance)
       is distinct from
       (old.type, old.default_marks, old.default_negative, old.numeric_answer, old.numeric_tolerance)
       and fn_question_is_locked(old.id) then
        raise exception 'question_locked' using errcode = 'PK010';
    end if;
    return new;
end;
$$;

create trigger trg_questions_guard_key
    before update on questions
    for each row execute function trg_questions_guard_key();

-- The correct options of a locked question cannot change, and its options cannot be added or removed.
create function trg_question_options_guard_key()
returns trigger
language plpgsql
as $$
begin
    if tg_op = 'INSERT' then
        if fn_question_is_locked(new.question_id) then
            raise exception 'question_locked' using errcode = 'PK010';
        end if;
        return new;
    elsif tg_op = 'DELETE' then
        if fn_question_is_locked(old.question_id) then
            raise exception 'question_locked' using errcode = 'PK010';
        end if;
        return old;
    end if;

    if (new.option_key, new.is_correct) is distinct from (old.option_key, old.is_correct)
       and fn_question_is_locked(old.question_id) then
        raise exception 'question_locked' using errcode = 'PK010';
    end if;
    return new;
end;
$$;

create trigger trg_question_options_guard_key
    before insert or update or delete on question_options
    for each row execute function trg_question_options_guard_key();
