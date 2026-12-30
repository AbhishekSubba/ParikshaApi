-- One step of checking a test that students cannot see yet. Who may take which step is the service's decision.
--   submit           draft or changes-requested -> submitted. The note of the last round is cleared.
--   approve          submitted -> approved
--   request-changes  submitted or approved -> changes-requested, with a note. A test that was scheduled goes back to draft.
-- p_submitted_at is when the version was sent that the Admin has on the screen. With another one in the table nothing is approved.
-- Returns ok | not_found | changed | wrong_state | open (students can already see it) | unknown_action
select app_drop_routine('fn_tests_review');

create function fn_tests_review(p_tenant_id uuid, p_user_id uuid, p_id uuid, p_action text, p_note text, p_now timestamptz, p_submitted_at timestamptz default null)
returns text
language plpgsql
as $$
declare
    t record;
begin
    select * into t from tests where id = p_id and tenant_id = p_tenant_id and deleted_at is null for update;
    if not found then
        return 'not_found';
    end if;
    if fn_test_is_open(p_id) then
        return 'open';
    end if;

    if p_action = 'submit' then
        if t.review_status not in ('draft', 'changes-requested') then
            return 'wrong_state';
        end if;
        update tests
        set review_status = 'submitted', review_note = null, submitted_by = p_user_id, submitted_at = p_now, reviewed_by = null, reviewed_at = null
        where id = p_id;
    elsif p_action = 'approve' then
        if t.review_status <> 'submitted' then
            return 'wrong_state';
        end if;
        if p_submitted_at is not null and t.submitted_at is distinct from p_submitted_at then
            return 'changed';
        end if;
        update tests
        set review_status = 'approved', review_note = null, reviewed_by = p_user_id, reviewed_at = p_now
        where id = p_id;
    elsif p_action = 'request-changes' then
        if t.review_status not in ('submitted', 'approved') then
            return 'wrong_state';
        end if;
        update tests
        set review_status = 'changes-requested', review_note = nullif(btrim(p_note), ''), reviewed_by = p_user_id, reviewed_at = p_now, status = 'draft'
        where id = p_id;
    else
        return 'unknown_action';
    end if;

    return 'ok';
end;
$$;
