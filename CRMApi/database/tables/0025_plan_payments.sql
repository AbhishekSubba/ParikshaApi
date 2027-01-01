-- 0025 Online payment for the yearly exam plans, and coupons for them.
--
-- On an existing database run ONLY this file (as pariksha_migrator) after 0024, then 03_routines.sql, before the new API starts.
-- It keeps every row.

set app.platform = 'on';

-- payments.plan_id is the fee plan. A yearly exam plan has its own column.
alter table payments add column exam_plan_id uuid null references exam_plans (id);
alter table payments drop constraint ck_payments_kind;
alter table payments add constraint ck_payments_kind check (kind in ('series', 'fee', 'plan'));
alter table payments drop constraint ck_payments_target;
alter table payments add constraint ck_payments_target check (
    (kind = 'series' and series_id is not null and plan_id is null and exam_plan_id is null)
    or (kind = 'fee' and plan_id is not null and series_id is null and exam_plan_id is null)
    or (kind = 'plan' and exam_plan_id is not null and series_id is null and plan_id is null));

create index ix_payments_exam_plan on payments (exam_plan_id) where exam_plan_id is not null;

-- One payment gives one plan, once.
create unique index ux_student_plans_payment on student_plans (payment_id) where payment_id is not null;

-- A coupon is for one series, for one yearly plan, or (both empty) for any series. It is never for series and plans at once.
alter table series_coupons add column exam_plan_id uuid null references exam_plans (id);
alter table series_coupons add constraint ck_series_coupons_target check (series_id is null or exam_plan_id is null);

create index ix_series_coupons_exam_plan on series_coupons (exam_plan_id) where exam_plan_id is not null;
