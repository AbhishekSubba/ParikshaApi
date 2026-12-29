-- A phone number as ten digits, or null when it is not an Indian mobile number. "+91 98765-43210", "098765 43210" and
-- "9876543210" are the same number. Pariksha.Domain.Crm.PhoneNumbers does the same in C#.
select app_drop_routine('fn_wa_phone');

create function fn_wa_phone(p_phone text)
returns text
language plpgsql
immutable
as $$
declare
    v_digits text := regexp_replace(coalesce(p_phone, ''), '[^0-9]', '', 'g');
begin
    if length(v_digits) = 12 and left(v_digits, 2) = '91' then
        v_digits := substr(v_digits, 3);
    elsif length(v_digits) = 11 and left(v_digits, 1) = '0' then
        v_digits := substr(v_digits, 2);
    end if;

    if v_digits ~ '^[6-9][0-9]{9}$' then
        return v_digits;
    end if;
    return null;
end;
$$;
