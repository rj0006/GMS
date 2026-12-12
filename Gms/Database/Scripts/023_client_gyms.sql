-- 023: the client's view of the gyms they belong to, QR check-in, joining a gym by QR, and data sharing consent.
-- These functions read other gyms' rows, so they are SECURITY DEFINER and use only app.client_id (never a client id from the request).

ALTER TABLE company_profile ADD COLUMN IF NOT EXISTS member_qr_token text NOT NULL DEFAULT replace(gen_random_uuid()::text, '-', '');

ALTER TABLE lead DROP CONSTRAINT IF EXISTS lead_source_check;
ALTER TABLE lead ADD CONSTRAINT lead_source_check CHECK (source IN ('WALK_IN', 'PHONE', 'REFERRAL', 'SOCIAL', 'WEBSITE', 'APP', 'OTHER'));

CREATE OR REPLACE FUNCTION current_client_id() RETURNS bigint
LANGUAGE sql STABLE
AS $$
    SELECT nullif(current_setting('app.client_id', true), '')::bigint
$$;

CREATE OR REPLACE FUNCTION client_gyms()
RETURNS TABLE (
    tenant_id    bigint,
    gym_name     text,
    logo_path    text,
    phone        text,
    city         text,
    member_id    bigint,
    member_no    bigint,
    is_active    boolean,
    plan_name    text,
    start_date   date,
    end_date     date,
    status       text,
    due          numeric,
    trainer_name text,
    share_data   boolean)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT m.tenant_id, cp.display_name, cp.logo_path, cp.phone::text, cp.city,
           m.id, m.member_no, m.is_active, cur.plan_name, cur.start_date, cur.end_date,
           CASE WHEN cur.id IS NULL THEN 'NONE'
                WHEN cur.end_date < (now() AT TIME ZONE cp.time_zone)::date THEN 'EXPIRED'
                ELSE 'ACTIVE' END,
           bal.due, tr.name, coalesce(cons.share_data, false)
    FROM member m
    JOIN company_profile cp ON cp.tenant_id = m.tenant_id
    JOIN tenant t ON t.id = m.tenant_id AND t.is_active
    LEFT JOIN staff tr ON tr.tenant_id = m.tenant_id AND tr.id = m.trainer_id
    LEFT JOIN client_gym_consent cons ON cons.client_id = m.client_id AND cons.tenant_id = m.tenant_id
    LEFT JOIN LATERAL (
        SELECT ms.id, ms.start_date, ms.end_date, p.name AS plan_name
        FROM membership ms JOIN membership_plan p ON p.tenant_id = ms.tenant_id AND p.id = ms.plan_id
        WHERE ms.tenant_id = m.tenant_id AND ms.member_id = m.id AND ms.status = 'ACTIVE'
        ORDER BY ms.end_date DESC, ms.id DESC LIMIT 1) cur ON true
    CROSS JOIN LATERAL (
        SELECT coalesce((SELECT sum(ms.price - ms.discount) FROM membership ms
                         WHERE ms.tenant_id = m.tenant_id AND ms.member_id = m.id AND ms.status = 'ACTIVE'), 0)
             - coalesce((SELECT sum(pay.amount) FROM payment pay
                         WHERE pay.tenant_id = m.tenant_id AND pay.member_id = m.id AND NOT pay.is_cancelled), 0) AS due) bal
    WHERE m.client_id = current_client_id()
    ORDER BY m.is_active DESC, cur.end_date DESC NULLS LAST
$$;

-- Same rules as the front desk check-in: active member, running plan, once a day.
CREATE OR REPLACE FUNCTION client_check_in(p_code text)
RETURNS TABLE (status text, message text, gym_name text)
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_tenant  bigint;
    v_gym     text;
    v_zone    text;
    v_member  member%ROWTYPE;
    v_end     date;
    v_today   date;
BEGIN
    SELECT cp.tenant_id, cp.display_name, cp.time_zone INTO v_tenant, v_gym, v_zone
    FROM company_profile cp JOIN tenant t ON t.id = cp.tenant_id AND t.is_active
    WHERE cp.member_qr_token = p_code;
    IF NOT FOUND THEN
        RETURN QUERY SELECT 'INVALID'::text, 'This QR code is not valid.'::text, NULL::text;
        RETURN;
    END IF;

    SELECT * INTO v_member FROM member WHERE tenant_id = v_tenant AND client_id = current_client_id();
    IF NOT FOUND OR NOT v_member.is_active THEN
        RETURN QUERY SELECT 'NOT_MEMBER'::text, 'You are not a member of this gym.'::text, v_gym;
        RETURN;
    END IF;

    v_today := (now() AT TIME ZONE v_zone)::date;
    SELECT max(ms.end_date) INTO v_end FROM membership ms WHERE ms.tenant_id = v_tenant AND ms.member_id = v_member.id AND ms.status = 'ACTIVE';
    IF v_end IS NULL THEN
        RETURN QUERY SELECT 'NO_PLAN'::text, 'You have no plan. Please ask the front desk.'::text, v_gym;
        RETURN;
    END IF;
    IF v_end < v_today THEN
        RETURN QUERY SELECT 'EXPIRED'::text, ('Your plan ended on ' || to_char(v_end, 'DD Mon YYYY') || '. Please renew.')::text, v_gym;
        RETURN;
    END IF;
    IF EXISTS (SELECT 1 FROM attendance a WHERE a.tenant_id = v_tenant AND a.member_id = v_member.id
               AND (a.check_in AT TIME ZONE v_zone)::date = v_today) THEN
        RETURN QUERY SELECT 'ALREADY'::text, 'You have already checked in today.'::text, v_gym;
        RETURN;
    END IF;

    INSERT INTO attendance (tenant_id, member_id) VALUES (v_tenant, v_member.id);
    RETURN QUERY SELECT 'OK'::text, 'Checked in. Have a good workout.'::text, v_gym;
END
$$;

-- The client scans the gym QR to ask for membership: the gym gets a lead with the source APP.
CREATE OR REPLACE FUNCTION client_enquire(p_code text)
RETURNS TABLE (status text, gym_name text)
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_tenant bigint;
    v_gym    text;
    v_zone   text;
    v_client client%ROWTYPE;
BEGIN
    SELECT cp.tenant_id, cp.display_name, cp.time_zone INTO v_tenant, v_gym, v_zone
    FROM company_profile cp JOIN tenant t ON t.id = cp.tenant_id AND t.is_active
    WHERE cp.member_qr_token = p_code;
    IF NOT FOUND THEN
        RETURN QUERY SELECT 'INVALID'::text, NULL::text;
        RETURN;
    END IF;

    SELECT * INTO v_client FROM client WHERE id = current_client_id();
    IF EXISTS (SELECT 1 FROM member WHERE tenant_id = v_tenant AND mobile = v_client.mobile) THEN
        RETURN QUERY SELECT 'MEMBER'::text, v_gym;
        RETURN;
    END IF;
    IF EXISTS (SELECT 1 FROM lead l WHERE l.tenant_id = v_tenant AND l.mobile = v_client.mobile AND l.status IN ('NEW', 'CONTACTED', 'TRIAL')) THEN
        RETURN QUERY SELECT 'OPEN'::text, v_gym;
        RETURN;
    END IF;

    INSERT INTO lead (tenant_id, name, mobile, source, notes, follow_up_on)
    VALUES (v_tenant, coalesce(v_client.name, 'App user'), v_client.mobile, 'APP', 'Asked to join from the app.', (now() AT TIME ZONE v_zone)::date);
    RETURN QUERY SELECT 'OK'::text, v_gym;
END
$$;

-- Only for a gym the client belongs to.
CREATE OR REPLACE FUNCTION client_set_consent(p_tenant_id bigint, p_share boolean) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM member WHERE tenant_id = p_tenant_id AND client_id = current_client_id()) THEN
        RETURN false;
    END IF;
    INSERT INTO client_gym_consent (client_id, tenant_id, share_data) VALUES (current_client_id(), p_tenant_id, p_share)
    ON CONFLICT (client_id, tenant_id) DO UPDATE SET share_data = EXCLUDED.share_data, updated_at = now();
    RETURN true;
END
$$;

REVOKE EXECUTE ON FUNCTION client_gyms() FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_check_in(text) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_enquire(text) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_set_consent(bigint, boolean) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION current_client_id() TO gms_app;
GRANT EXECUTE ON FUNCTION client_gyms() TO gms_app;
GRANT EXECUTE ON FUNCTION client_check_in(text) TO gms_app;
GRANT EXECUTE ON FUNCTION client_enquire(text) TO gms_app;
GRANT EXECUTE ON FUNCTION client_set_consent(bigint, boolean) TO gms_app;
