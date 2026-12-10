-- 014: email reminders for plans that end soon. The background worker runs without a tenant, so it
-- only calls these functions; gms_app has no table access to reminder_log.

CREATE TABLE IF NOT EXISTS reminder_log (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id     bigint      NOT NULL REFERENCES tenant (id),
    membership_id bigint      NOT NULL,
    kind          varchar(12) NOT NULL CHECK (kind IN ('EXPIRY_3', 'EXPIRY_0')),
    email         citext      NOT NULL,
    status        varchar(8)  NOT NULL CHECK (status IN ('SENT', 'FAILED')),
    attempts      int         NOT NULL DEFAULT 1,
    last_tried_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (membership_id, kind),
    FOREIGN KEY (tenant_id, membership_id) REFERENCES membership (tenant_id, id)
);

-- Plans ending in 3 days or today, not renewed, for active members with an email, from 9 am gym time.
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
      AND t.is_active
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

CREATE OR REPLACE FUNCTION reminder_record(
    p_tenant_id bigint, p_membership_id bigint, p_kind text, p_email text, p_sent boolean)
RETURNS void
LANGUAGE sql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    INSERT INTO reminder_log (tenant_id, membership_id, kind, email, status)
    VALUES (p_tenant_id, p_membership_id, p_kind, p_email, CASE WHEN p_sent THEN 'SENT' ELSE 'FAILED' END)
    ON CONFLICT (membership_id, kind) DO UPDATE
        SET status = EXCLUDED.status, email = EXCLUDED.email,
            attempts = reminder_log.attempts + 1, last_tried_at = now()
$$;

REVOKE ALL ON FUNCTION reminder_due() FROM PUBLIC;
REVOKE ALL ON FUNCTION reminder_record(bigint, bigint, text, text, boolean) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION reminder_due() TO gms_app;
GRANT EXECUTE ON FUNCTION reminder_record(bigint, bigint, text, text, boolean) TO gms_app;
