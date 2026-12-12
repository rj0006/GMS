-- 022: client accounts (a person, not a gym row). Client data has no tenant_id: it is isolated by app.client_id.
-- Sign-in, OTP and refresh tokens are reached only through the SECURITY DEFINER functions below.

CREATE OR REPLACE PROCEDURE apply_client_rls(p_table regclass, p_column text DEFAULT 'client_id')
LANGUAGE plpgsql
AS $$
BEGIN
    EXECUTE format('ALTER TABLE %s ENABLE ROW LEVEL SECURITY', p_table);
    EXECUTE format('ALTER TABLE %s FORCE ROW LEVEL SECURITY', p_table);
    EXECUTE format('DROP POLICY IF EXISTS client_isolation ON %s', p_table);
    EXECUTE format(
        'CREATE POLICY client_isolation ON %s USING (%I = nullif(current_setting(''app.client_id'', true), '''')::bigint) WITH CHECK (%I = nullif(current_setting(''app.client_id'', true), '''')::bigint)',
        p_table, p_column, p_column);
END
$$;

CREATE TABLE IF NOT EXISTS client (
    id              bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    mobile          varchar(10) NOT NULL UNIQUE CHECK (mobile ~ '^[0-9]{10}$'),
    name            text,
    gender          varchar(1)  CHECK (gender IN ('M', 'F', 'O')),
    birth_date      date,
    height_cm       numeric(5,1) CHECK (height_cm BETWEEN 80 AND 250),
    food_type       varchar(7)  CHECK (food_type IN ('VEG', 'EGG', 'NONVEG')),
    goal            varchar(15) CHECK (goal IN ('FAT_LOSS', 'MUSCLE_GAIN', 'STRENGTH', 'GENERAL_FITNESS')),
    level           varchar(12) CHECK (level IN ('BEGINNER', 'INTERMEDIATE', 'ADVANCED')),
    days_per_week   int         CHECK (days_per_week BETWEEN 1 AND 7),
    dislikes        text,
    health_notes    text,
    onboarded       boolean     NOT NULL DEFAULT false,
    created_at      timestamptz NOT NULL DEFAULT now(),
    modified_at     timestamptz
);

CALL apply_client_rls('client', 'id');
GRANT SELECT, UPDATE ON client TO gms_app;

CREATE TABLE IF NOT EXISTS client_device (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id  bigint      NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    push_token text        NOT NULL,
    platform   varchar(10),
    updated_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (client_id, push_token)
);

CALL apply_client_rls('client_device');
GRANT SELECT, INSERT, UPDATE, DELETE ON client_device TO gms_app;

-- Which gym may see the client's own data (workouts, meals, measurements). Off until the client agrees.
CREATE TABLE IF NOT EXISTS client_gym_consent (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id  bigint      NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    tenant_id  bigint      NOT NULL REFERENCES tenant (id),
    share_data boolean     NOT NULL DEFAULT false,
    updated_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (client_id, tenant_id)
);

CALL apply_client_rls('client_gym_consent');
GRANT SELECT, INSERT, UPDATE ON client_gym_consent TO gms_app;

CREATE TABLE IF NOT EXISTS client_otp (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    mobile     varchar(10) NOT NULL,
    code_hash  bytea       NOT NULL,
    expires_at timestamptz NOT NULL,
    attempts   int         NOT NULL DEFAULT 0,
    used_at    timestamptz,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_client_otp_mobile ON client_otp (mobile, created_at DESC);

CREATE TABLE IF NOT EXISTS client_refresh_token (
    id             bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id      bigint      NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    token_hash     bytea       NOT NULL UNIQUE,
    expires_at     timestamptz NOT NULL,
    revoked_at     timestamptz,
    replaced_by_id bigint,
    created_ip     inet,
    user_agent     text,
    created_at     timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_client_refresh_client ON client_refresh_token (client_id) WHERE revoked_at IS NULL;

ALTER TABLE member ADD COLUMN IF NOT EXISTS client_id bigint REFERENCES client (id) ON DELETE SET NULL;
CREATE INDEX IF NOT EXISTS ix_member_client ON member (client_id) WHERE client_id IS NOT NULL;

-- A member whose mobile number belongs to a client is linked to that client automatically.
CREATE OR REPLACE FUNCTION member_link_client() RETURNS trigger
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    IF TG_OP = 'INSERT' OR NEW.mobile IS DISTINCT FROM OLD.mobile THEN
        SELECT c.id INTO NEW.client_id FROM client c WHERE c.mobile = NEW.mobile::varchar(10);
    END IF;
    RETURN NEW;
END
$$;

DROP TRIGGER IF EXISTS trg_member_link_client ON member;
CREATE TRIGGER trg_member_link_client BEFORE INSERT OR UPDATE OF mobile ON member
    FOR EACH ROW EXECUTE FUNCTION member_link_client();

-- Returns OK, TOO_SOON (one code per 30 seconds) or LIMIT (three codes per 15 minutes).
CREATE OR REPLACE FUNCTION client_otp_create(p_mobile text, p_code_hash bytea) RETURNS text
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM client_otp WHERE mobile = p_mobile AND created_at > now() - interval '30 seconds') THEN
        RETURN 'TOO_SOON';
    END IF;
    IF (SELECT count(*) FROM client_otp WHERE mobile = p_mobile AND created_at > now() - interval '15 minutes') >= 3 THEN
        RETURN 'LIMIT';
    END IF;
    INSERT INTO client_otp (mobile, code_hash, expires_at) VALUES (p_mobile, p_code_hash, now() + interval '5 minutes');
    RETURN 'OK';
END
$$;

-- A right code is spent once and gives the client id; the client row is made on first sign-in.
-- Five wrong tries end the code. Existing members with this mobile number are linked.
CREATE OR REPLACE FUNCTION client_otp_verify(p_mobile text, p_code_hash bytea)
RETURNS TABLE (status text, client_id bigint, is_new boolean)
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_otp   client_otp%ROWTYPE;
    v_id    bigint;
    v_new   boolean := false;
BEGIN
    SELECT * INTO v_otp FROM client_otp
    WHERE mobile = p_mobile AND used_at IS NULL AND expires_at > now() AND attempts < 5
    ORDER BY id DESC LIMIT 1 FOR UPDATE;

    IF NOT FOUND THEN
        RETURN QUERY SELECT 'INVALID'::text, NULL::bigint, false;
        RETURN;
    END IF;

    IF v_otp.code_hash <> p_code_hash THEN
        UPDATE client_otp SET attempts = attempts + 1 WHERE id = v_otp.id;
        RETURN QUERY SELECT 'INVALID'::text, NULL::bigint, false;
        RETURN;
    END IF;

    UPDATE client_otp SET used_at = now() WHERE id = v_otp.id;

    SELECT c.id INTO v_id FROM client c WHERE c.mobile = p_mobile;
    IF v_id IS NULL THEN
        INSERT INTO client (mobile) VALUES (p_mobile) RETURNING id INTO v_id;
        v_new := true;
    END IF;

    UPDATE member SET client_id = v_id WHERE mobile = p_mobile AND member.client_id IS NULL;
    RETURN QUERY SELECT 'OK'::text, v_id, v_new;
END
$$;

-- An email on file for this mobile number (member first, then lead), used to send the code.
CREATE OR REPLACE FUNCTION client_contact_email(p_mobile text) RETURNS text
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT email::text FROM (
        SELECT email, created_at FROM member WHERE mobile = p_mobile AND email IS NOT NULL
        UNION ALL
        SELECT email, created_at FROM lead WHERE mobile = p_mobile AND email IS NOT NULL
    ) x ORDER BY created_at DESC LIMIT 1
$$;

CREATE OR REPLACE FUNCTION client_refresh_create(p_client_id bigint, p_hash bytea, p_expires timestamptz, p_ip inet, p_agent text)
RETURNS bigint
LANGUAGE sql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    INSERT INTO client_refresh_token (client_id, token_hash, expires_at, created_ip, user_agent)
    VALUES (p_client_id, p_hash, p_expires, p_ip, p_agent) RETURNING id
$$;

-- Swaps a valid refresh token for a new one. A token that was already used revokes all of the client's tokens.
CREATE OR REPLACE FUNCTION client_refresh_rotate(p_old_hash bytea, p_new_hash bytea, p_expires timestamptz, p_ip inet, p_agent text)
RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_old client_refresh_token%ROWTYPE;
    v_new bigint;
BEGIN
    SELECT * INTO v_old FROM client_refresh_token WHERE token_hash = p_old_hash FOR UPDATE;
    IF NOT FOUND THEN
        RETURN NULL;
    END IF;
    IF v_old.revoked_at IS NOT NULL THEN
        UPDATE client_refresh_token SET revoked_at = now() WHERE client_id = v_old.client_id AND revoked_at IS NULL;
        RETURN NULL;
    END IF;
    IF v_old.expires_at <= now() THEN
        RETURN NULL;
    END IF;

    INSERT INTO client_refresh_token (client_id, token_hash, expires_at, created_ip, user_agent)
    VALUES (v_old.client_id, p_new_hash, p_expires, p_ip, p_agent) RETURNING id INTO v_new;
    UPDATE client_refresh_token SET revoked_at = now(), replaced_by_id = v_new WHERE id = v_old.id;
    RETURN v_old.client_id;
END
$$;

CREATE OR REPLACE FUNCTION client_refresh_revoke(p_hash bytea) RETURNS void
LANGUAGE sql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    UPDATE client_refresh_token SET revoked_at = now() WHERE token_hash = p_hash AND revoked_at IS NULL
$$;

-- Deletes the signed-in client's account and personal data. Gym records stay; members are unlinked.
CREATE OR REPLACE FUNCTION client_delete_me() RETURNS void
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_id bigint := nullif(current_setting('app.client_id', true), '')::bigint;
BEGIN
    IF v_id IS NULL THEN
        RAISE EXCEPTION 'Not signed in.' USING ERRCODE = 'P0001';
    END IF;
    DELETE FROM client WHERE id = v_id;
END
$$;

REVOKE EXECUTE ON FUNCTION client_otp_create(text, bytea) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_otp_verify(text, bytea) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_contact_email(text) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_refresh_create(bigint, bytea, timestamptz, inet, text) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_refresh_rotate(bytea, bytea, timestamptz, inet, text) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_refresh_revoke(bytea) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_delete_me() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION client_otp_create(text, bytea) TO gms_app;
GRANT EXECUTE ON FUNCTION client_otp_verify(text, bytea) TO gms_app;
GRANT EXECUTE ON FUNCTION client_contact_email(text) TO gms_app;
GRANT EXECUTE ON FUNCTION client_refresh_create(bigint, bytea, timestamptz, inet, text) TO gms_app;
GRANT EXECUTE ON FUNCTION client_refresh_rotate(bytea, bytea, timestamptz, inet, text) TO gms_app;
GRANT EXECUTE ON FUNCTION client_refresh_revoke(bytea) TO gms_app;
GRANT EXECUTE ON FUNCTION client_delete_me() TO gms_app;
