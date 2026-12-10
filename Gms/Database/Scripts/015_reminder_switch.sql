-- 015: per-gym switch for email reminders.

ALTER TABLE company_profile ADD COLUMN IF NOT EXISTS email_reminders boolean NOT NULL DEFAULT true;

CREATE OR REPLACE FUNCTION reminder_due()
RETURNS TABLE (
    tenant_id     bigint,
    membership_id bigint,
    kind          text,
    member_name   text,
    email         text,
    end_date      date,
    plan_name     text,
    gym_name      text,
    gym_phone     text)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT ms.tenant_id, ms.id, k.kind, m.name, m.email::text, ms.end_date, p.name, cp.display_name, cp.phone::text
    FROM membership ms
    JOIN member m ON m.tenant_id = ms.tenant_id AND m.id = ms.member_id
    JOIN membership_plan p ON p.tenant_id = ms.tenant_id AND p.id = ms.plan_id
    JOIN tenant t ON t.id = ms.tenant_id
    JOIN company_profile cp ON cp.tenant_id = ms.tenant_id
    CROSS JOIN LATERAL (SELECT (now() AT TIME ZONE cp.time_zone)::date AS today,
                               extract(hour FROM now() AT TIME ZONE cp.time_zone) AS hour) tz
    JOIN LATERAL (VALUES ('EXPIRY_3', 3), ('EXPIRY_0', 0)) AS k (kind, days) ON ms.end_date = tz.today + k.days
    WHERE ms.status = 'ACTIVE'
      AND m.is_active AND m.email IS NOT NULL
      AND t.is_active AND cp.email_reminders
      AND tz.hour >= 9
      AND NOT EXISTS (SELECT 1 FROM membership n
                      WHERE n.tenant_id = ms.tenant_id AND n.member_id = ms.member_id
                        AND n.status = 'ACTIVE' AND n.end_date > ms.end_date)
      AND NOT EXISTS (SELECT 1 FROM reminder_log l
                      WHERE l.membership_id = ms.id AND l.kind = k.kind
                        AND (l.status = 'SENT' OR l.attempts >= 3))
    ORDER BY ms.tenant_id, ms.id
    LIMIT 200
$$;
