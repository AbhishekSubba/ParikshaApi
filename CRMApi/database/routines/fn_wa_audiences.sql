-- The groups a campaign can go to, with how many people each holds. recipients agreed to WhatsApp messages;
-- skipped did not, and will not get the message. The two fixed groups come first, then one group for each batch.
-- name is the batch name for a batch group and null for the other two.
select app_drop_routine('fn_wa_audiences');

create function fn_wa_audiences(p_tenant_id uuid, p_today date)
returns table (key text, name text, recipients integer, skipped integer)
language plpgsql
stable
as $$
#variable_conflict use_column
begin
    return query
    with keys as (
        select 'overdue-fees'::text as key, null::text as name, 0 as sort_no
        union all
        select 'all-students', null, 1
        union all
        select 'batch:' || b.id::text, b.name, 2
        from batches b
        where b.tenant_id = p_tenant_id and b.deleted_at is null
    )
    select k.key,
           k.name,
           (count(*) filter (where m.opted_in))::integer,
           (count(*) filter (where not m.opted_in))::integer
    from keys k
    left join lateral fn_wa_audience_members(p_tenant_id, k.key, p_today) m on true
    group by k.key, k.name, k.sort_no
    order by k.sort_no, lower(k.name), k.key;
end;
$$;
