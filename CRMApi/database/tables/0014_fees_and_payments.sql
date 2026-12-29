-- 0014 Fee plans, payments, GST receipts and Razorpay webhook events (Module 6).
--
-- Money rules, in the order they matter:
--   * Every amount is rupees, numeric(12,2), GST included. A receipt splits it into taxable value and tax.
--   * A payment is either a test series bought online (kind 'series') or money towards a student's fee plan
--     (kind 'fee', online or written down by the accounts team).
--   * A paid payment has exactly one receipt. Receipt numbers are gapless for each institute, document type and
--     financial year (April to March), because the counter row is locked in the same transaction as the receipt.
--   * A refund is a credit note with its own number series. The receipt is never changed or deleted.

set app.platform = 'on';

-- One plan for each student: what the family owes and when. total_fee is what is payable after the scholarship.
create table fee_plans (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    student_id          uuid            not null references users (id),
    batch_id            uuid            null references batches (id),
    lead_id             uuid            null references leads (id),
    course_fee          numeric(12,2)   not null,
    scholarship_percent numeric(5,2)    not null default 0,
    total_fee           numeric(12,2)   not null,
    status              text            not null default 'active',
    created_by          uuid            null references users (id),
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),
    deleted_at          timestamptz     null,

    constraint ck_fee_plans_status check (status in ('active', 'cancelled')),
    constraint ck_fee_plans_amounts check (course_fee > 0 and total_fee > 0 and total_fee <= course_fee),
    constraint ck_fee_plans_scholarship check (scholarship_percent between 0 and 100)
);

create unique index ux_fee_plans_student on fee_plans (student_id) where status = 'active' and deleted_at is null;
create index ix_fee_plans_batch on fee_plans (tenant_id, batch_id) where status = 'active' and deleted_at is null;
create index ix_fee_plans_lead on fee_plans (lead_id) where lead_id is not null;
create index ix_fee_plans_created_by on fee_plans (created_by) where created_by is not null;

create trigger trg_fee_plans_updated_at
    before update on fee_plans
    for each row execute function trg_set_updated_at();

alter table fee_plans enable row level security;
alter table fee_plans force row level security;

create policy fee_plans_tenant_isolation on fee_plans
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on fee_plans to pariksha_app;


create table fee_instalments (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    plan_id             uuid            not null references fee_plans (id),
    no                  smallint        not null,
    amount              numeric(12,2)   not null,
    due_on              date            not null,
    paid_amount         numeric(12,2)   not null default 0,
    -- The day the last part was paid.
    paid_on             date            null,
    created_at          timestamptz     not null default now(),
    updated_at          timestamptz     not null default now(),

    constraint uq_fee_instalments_no unique (plan_id, no),
    constraint ck_fee_instalments_no check (no between 1 and 24),
    constraint ck_fee_instalments_amount check (amount > 0),
    constraint ck_fee_instalments_paid check (paid_amount >= 0 and paid_amount <= amount)
);

-- The dues lists read the open instalments by day.
create index ix_fee_instalments_open on fee_instalments (tenant_id, due_on) where paid_amount < amount;
create index ix_fee_instalments_tenant on fee_instalments (tenant_id);

create trigger trg_fee_instalments_updated_at
    before update on fee_instalments
    for each row execute function trg_set_updated_at();

alter table fee_instalments enable row level security;
alter table fee_instalments force row level security;

create policy fee_instalments_tenant_isolation on fee_instalments
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on fee_instalments to pariksha_app;


create table payments (
    id                      uuid            primary key default gen_random_uuid(),
    tenant_id               uuid            not null references tenants (id),
    student_id              uuid            not null references users (id),
    kind                    text            not null,
    -- created: waiting for the student to pay. paid. failed. abandoned: nobody paid within a day.
    -- refunded: the whole amount was given back.
    status                  text            not null default 'created',
    -- online is Razorpay. The rest are written down by hand.
    mode                    text            not null,
    -- What the student sees, for example "UPI" or "Card ····1234".
    method                  text            null,
    amount                  numeric(12,2)   not null,
    currency                char(3)         not null default 'INR',
    series_id               uuid            null references test_series (id),
    coupon_id               uuid            null references series_coupons (id),
    list_price              numeric(12,2)   null,
    discount                numeric(12,2)   null,
    plan_id                 uuid            null references fee_plans (id),
    -- A UPI reference, a cheque number or a bank reference.
    reference               text            null,
    razorpay_order_id       text            null,
    razorpay_payment_id     text            null,
    failure_reason          text            null,
    -- The day (India time) the money came in, which decides the financial year of the receipt.
    paid_on                 date            null,
    paid_at                 timestamptz     null,
    refunded_amount         numeric(12,2)   not null default 0,
    refunded_at             timestamptz     null,
    refund_reason           text            null,
    razorpay_refund_id      text            null,
    recorded_by             uuid            null references users (id),
    note                    text            null,
    created_at              timestamptz     not null default now(),
    updated_at              timestamptz     not null default now(),

    constraint ck_payments_kind check (kind in ('series', 'fee')),
    constraint ck_payments_status check (status in ('created', 'paid', 'failed', 'abandoned', 'refunded')),
    constraint ck_payments_mode check (mode in ('online', 'cash', 'upi', 'card', 'bank-transfer', 'cheque')),
    constraint ck_payments_amount check (amount > 0),
    constraint ck_payments_currency check (currency = 'INR'),
    constraint ck_payments_target check (
        (kind = 'series' and series_id is not null and plan_id is null)
        or (kind = 'fee' and plan_id is not null and series_id is null)),
    -- A paid payment says when. A payment that was never paid does not.
    constraint ck_payments_paid check ((status in ('paid', 'refunded')) = (paid_at is not null and paid_on is not null)),
    constraint ck_payments_refund check (
        (status = 'refunded' and refunded_amount = amount and refunded_at is not null) or (status <> 'refunded' and refunded_amount = 0)),
    -- Only online payments wait for the student. A payment that is written down is already paid.
    constraint ck_payments_online check (mode = 'online' or status = 'paid' or status = 'refunded'),
    constraint ck_payments_discount check (
        (list_price is null and discount is null) or (list_price is not null and discount is not null and discount >= 0 and discount < list_price))
);

create unique index ux_payments_order on payments (razorpay_order_id) where razorpay_order_id is not null;
create unique index ux_payments_razorpay_payment on payments (razorpay_payment_id) where razorpay_payment_id is not null;
create index ix_payments_student on payments (student_id, created_at desc);
create index ix_payments_ledger on payments (tenant_id, paid_on desc) where status in ('paid', 'refunded');
create index ix_payments_plan on payments (plan_id) where plan_id is not null;
create index ix_payments_series on payments (series_id) where series_id is not null;
create index ix_payments_coupon on payments (coupon_id) where coupon_id is not null;
create index ix_payments_recorded_by on payments (recorded_by) where recorded_by is not null;
-- The sweep looks for orders nobody paid.
create index ix_payments_waiting on payments (created_at) where status = 'created';

create trigger trg_payments_updated_at
    before update on payments
    for each row execute function trg_set_updated_at();

alter table payments enable row level security;
alter table payments force row level security;

create policy payments_tenant_isolation on payments
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on payments to pariksha_app;

-- Module 3 left series_subscriptions.payment_id without a foreign key until payments existed.
alter table series_subscriptions
    add constraint fk_series_subscriptions_payment foreign key (payment_id) references payments (id);


-- Which instalment a payment paid, and how much of it.
create table payment_allocations (
    payment_id          uuid            not null references payments (id),
    instalment_id       uuid            not null references fee_instalments (id),
    tenant_id           uuid            not null references tenants (id),
    amount              numeric(12,2)   not null,
    created_at          timestamptz     not null default now(),

    primary key (payment_id, instalment_id),
    constraint ck_payment_allocations_amount check (amount > 0)
);

create index ix_payment_allocations_instalment on payment_allocations (instalment_id);
create index ix_payment_allocations_tenant on payment_allocations (tenant_id);

alter table payment_allocations enable row level security;
alter table payment_allocations force row level security;

create policy payment_allocations_tenant_isolation on payment_allocations
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert on payment_allocations to pariksha_app;


-- The number of the last receipt of each type and year. fn_receipts_issue locks the row, so numbers have no gaps.
create table receipt_counters (
    tenant_id           uuid            not null references tenants (id),
    doc_type            text            not null,
    -- The year the financial year starts in: 2026 is April 2026 to March 2027.
    fy                  smallint        not null,
    last_seq            integer         not null default 0,

    primary key (tenant_id, doc_type, fy),
    constraint ck_receipt_counters_type check (doc_type in ('receipt', 'tax-invoice', 'credit-note')),
    constraint ck_receipt_counters_seq check (last_seq >= 0)
);

alter table receipt_counters enable row level security;
alter table receipt_counters force row level security;

create policy receipt_counters_tenant_isolation on receipt_counters
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on receipt_counters to pariksha_app;


-- The document the family keeps. Everything on it is copied at the moment it is issued, so changing the institute's
-- address or the student's name later does not change an old receipt. Never updated, never deleted.
create table receipts (
    id                  uuid            primary key default gen_random_uuid(),
    tenant_id           uuid            not null references tenants (id),
    payment_id          uuid            not null references payments (id),
    -- receipt: the institute is not registered for GST. tax-invoice: it is. credit-note: money given back.
    doc_type            text            not null,
    number              text            not null,
    fy                  smallint        not null,
    seq                 integer         not null,
    issued_on           date            not null,
    student_id          uuid            not null references users (id),
    student_name        text            not null,
    description         text            not null,
    total               numeric(12,2)   not null,
    taxable             numeric(12,2)   not null,
    gst_rate            numeric(5,2)    not null default 0,
    cgst                numeric(12,2)   not null default 0,
    sgst                numeric(12,2)   not null default 0,
    igst                numeric(12,2)   not null default 0,
    place_of_supply     char(2)         not null,
    seller_name         text            not null,
    seller_gstin        text            null,
    seller_address      text            not null,
    seller_state_code   char(2)         not null,
    sac_code            text            not null,
    -- For a credit note: the receipt it takes back.
    related_receipt_id  uuid            null references receipts (id),
    created_at          timestamptz     not null default now(),

    constraint ck_receipts_type check (doc_type in ('receipt', 'tax-invoice', 'credit-note')),
    constraint ck_receipts_number check (length(number) between 5 and 16),
    constraint ck_receipts_amounts check (total > 0 and taxable > 0 and cgst >= 0 and sgst >= 0 and igst >= 0),
    -- Taxable value plus tax is the total, to the paisa. The database refuses a receipt that does not add up.
    constraint ck_receipts_adds_up check (taxable + cgst + sgst + igst = total),
    -- Inside one state the tax is half central and half state. Between states it is all integrated.
    constraint ck_receipts_tax_kind check (not (igst > 0 and (cgst > 0 or sgst > 0)) and cgst = sgst),
    constraint ck_receipts_credit_note check ((doc_type = 'credit-note') = (related_receipt_id is not null)),
    constraint ck_receipts_gstin check (doc_type <> 'tax-invoice' or seller_gstin is not null)
);

create unique index ux_receipts_number on receipts (tenant_id, number);
create unique index ux_receipts_series on receipts (tenant_id, doc_type, fy, seq);
-- One receipt and at most one credit note for a payment.
create unique index ux_receipts_payment on receipts (payment_id, (doc_type = 'credit-note'));
create index ix_receipts_student on receipts (student_id, issued_on desc);
create index ix_receipts_ledger on receipts (tenant_id, issued_on desc);
create index ix_receipts_related on receipts (related_receipt_id) where related_receipt_id is not null;

alter table receipts enable row level security;
alter table receipts force row level security;

create policy receipts_tenant_isolation on receipts
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert on receipts to pariksha_app;


-- Razorpay may send the same webhook more than once. The event id says whether this one was already handled.
create table razorpay_events (
    id                  bigint          generated always as identity primary key,
    tenant_id           uuid            not null references tenants (id),
    event_id            text            not null,
    event               text            not null,
    outcome             text            not null default 'received',
    received_at         timestamptz     not null default now(),

    constraint uq_razorpay_events unique (tenant_id, event_id)
);

create index ix_razorpay_events_tenant on razorpay_events (tenant_id, received_at desc);

alter table razorpay_events enable row level security;
alter table razorpay_events force row level security;

create policy razorpay_events_tenant_isolation on razorpay_events
    using (app_is_platform() or tenant_id = (select app_tenant_id()))
    with check (app_is_platform() or tenant_id = (select app_tenant_id()));

grant select, insert, update on razorpay_events to pariksha_app;

set app.platform = '';
