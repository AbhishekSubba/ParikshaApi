-- WhatsApp's answer for a template: approved or rejected (with its reason). It applies only to the submission it is about, so
-- an answer for an older text never decides a template that was changed since. Returns whether it applied.
select app_drop_routine('fn_wa_templates_review');

create function fn_wa_templates_review(
    p_tenant_id uuid,
    p_id uuid,
    p_provider_template_id text,
    p_status text,
    p_reason text)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
begin
    if p_status not in ('approved', 'rejected') then
        return false;
    end if;

    update whatsapp_templates t
    set status = p_status,
        reviewed_at = now(),
        rejection_reason = case when p_status = 'rejected'
                                then coalesce(nullif(btrim(p_reason), ''), 'WhatsApp did not say why.') end
    where t.id = p_id
      and t.tenant_id = p_tenant_id
      and t.status = 'in-review'
      and t.provider_template_id = p_provider_template_id
      and t.deleted_at is null;

    return found;
end;
$$;
