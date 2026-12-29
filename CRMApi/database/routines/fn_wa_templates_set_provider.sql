-- Writes down the id WhatsApp gave a template that was sent for approval. It applies only while the template is still waiting,
-- has no id yet and still has the text that was sent (it could have been changed in the meantime). Returns whether it applied.
select app_drop_routine('fn_wa_templates_set_provider');

create function fn_wa_templates_set_provider(p_tenant_id uuid, p_id uuid, p_body text, p_provider_template_id text)
returns boolean
language plpgsql
as $$
#variable_conflict use_column
begin
    update whatsapp_templates t
    set provider_template_id = p_provider_template_id
    where t.id = p_id
      and t.tenant_id = p_tenant_id
      and t.status = 'in-review'
      and t.provider_template_id is null
      and t.body = p_body
      and t.deleted_at is null;

    return found;
end;
$$;
