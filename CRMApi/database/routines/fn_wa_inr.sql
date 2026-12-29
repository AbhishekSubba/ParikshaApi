-- An amount the way families read it: the rupee sign and Indian grouping, "₹1,20,000". Paise are shown only when there are some,
-- "₹1,234.50". Pariksha.Domain.Messaging.MessageFormat.Rupees does the same in C#.
select app_drop_routine('fn_wa_inr');

create function fn_wa_inr(p_amount numeric)
returns text
language plpgsql
immutable
as $$
declare
    v_abs numeric := abs(round(p_amount, 2));
    v_whole text := trunc(v_abs)::text;
    v_paise integer := round((v_abs - trunc(v_abs)) * 100)::integer;
    v_grouped text;
begin
    if p_amount is null then
        return null;
    end if;

    -- A comma goes after every digit that has an odd number of digits behind it: 1234567 -> 12,34,567.
    v_grouped := regexp_replace(v_whole, '([0-9])(?=([0-9][0-9])+[0-9]$)', '\1,', 'g');

    return (case when p_amount < 0 then '-' else '' end)
        || '₹' || v_grouped
        || (case when v_paise = 0 then '' else '.' || lpad(v_paise::text, 2, '0') end);
end;
$$;
