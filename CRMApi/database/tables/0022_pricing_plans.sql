-- 0022 The cards of the public pricing page, so an Admin can decide what each one shows. They were fixed text in the C# code before.
--
-- On an existing database run ONLY this file (as pariksha_migrator), then 03_routines.sql, before the new API starts. It adds one table
-- with the three cards as they were, all of them shown in full. It does not depend on 0021.

set app.platform = 'on';

-- The cards are fixed: the application can change them, but not add or delete one. So there is no deleted_at.
create table pricing_plans (
    id              text            primary key,
    position        smallint        not null,
    name            text            not null,
    tag             text            not null default '',
    summary         text            not null default '',
    -- Rupees, GST included.
    price           numeric(12,2)   not null,
    price_note      text            not null default '',
    -- Every line of the card in order. The ones also in hidden_features are kept but not shown.
    features        text[]          not null default '{}',
    hidden_features text[]          not null default '{}',
    highlighted     boolean         not null default false,
    cta             text            not null default '',
    -- Where the button leads: to the list of series, or to sign-in.
    action          text            not null,
    is_visible      boolean         not null default true,
    -- The parts of the card that are not shown. The note goes with the price.
    hidden_parts    text[]          not null default '{}',
    created_at      timestamptz     not null default now(),
    updated_at      timestamptz     not null default now(),
    updated_by      uuid            null references users (id),
    constraint ux_pricing_plans_position unique (position),
    constraint ck_pricing_plans_name check (length(btrim(name)) > 0),
    constraint ck_pricing_plans_price check (price > 0),
    constraint ck_pricing_plans_action check (action in ('browse', 'buy')),
    constraint ck_pricing_plans_hidden_features check (hidden_features <@ features),
    constraint ck_pricing_plans_hidden_parts check (hidden_parts <@ array['tag', 'summary', 'price', 'button'])
);

create trigger trg_pricing_plans_updated_at
    before update on pricing_plans
    for each row execute function trg_set_updated_at();

grant select, update on pricing_plans to pariksha_app;

insert into pricing_plans (id, position, name, tag, summary, price, price_note, highlighted, cta, action, features) values
    ('plan-single', 1, 'Single series', 'One exam', 'Everything for one exam, for one year.', 2999, 'per series', false, 'Choose a series', 'browse',
     array['All full tests and chapter tests', 'Rank, percentile and topic analysis', 'Solutions for every question', 'Bookmarks and practice sets', 'Valid for 12 months']),
    ('plan-all-access', 2, 'All-access', 'Best value', 'Every test series on Pariksha4U for a full year.', 7999, 'for 12 months', true, 'Get all-access', 'buy',
     array['Every series, current and new', 'Everything in Single series', 'Live all-India ranking on every test', 'Priority doubt support on WhatsApp', 'Valid for 12 months']),
    ('plan-crash', 3, 'Crash course', '60 days', 'High-yield tests for the last two months.', 1499, 'for 60 days', false, 'Start crash course', 'buy',
     array['12 full-length mock tests', 'Previous year question sets', 'Rank, percentile and topic analysis', 'Solutions for every question', 'Ends 60 days after you start']);
