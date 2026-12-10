-- 009: functions that run before the tenant is known (login, token refresh), plus
-- create_tenant() for onboarding.
--
-- The SECURITY DEFINER functions run as the script owner. Because the tables use FORCE ROW LEVEL
-- SECURITY, that owner must be a superuser or have BYPASSRLS (postgres does), otherwise these
-- lookups would see no rows. Each returns only the fields its caller needs.
-- Text parameters are cast to citext inside: a citext column compared with a text value
-- otherwise compares case-sensitively.

CREATE OR REPLACE FUNCTION auth_find_user(p_login text)
RETURNS TABLE (
    user_id          bigint,
    tenant_id        bigint,
    display_name     text,
    password_hash    text,
    role_id          bigint,
    role_name        text,
    culture          text,
    time_zone        text,
    security_stamp   uuid,
    is_active        boolean,
    tenant_is_active boolean,
    lockout_end      timestamptz)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT u.id, u.tenant_id, u.display_name, u.password_hash, u.role_id, r.name::text,
           u.culture, coalesce(cp.time_zone, 'Asia/Kolkata'), u.security_stamp,
           u.is_active AND r.is_active, t.is_active, u.lockout_end
    FROM app_user u
    JOIN tenant t ON t.id = u.tenant_id
    JOIN role r ON r.tenant_id = u.tenant_id AND r.id = u.role_id
    LEFT JOIN company_profile cp ON cp.tenant_id = u.tenant_id
    WHERE u.login = p_login::citext
$$;

-- Success: reset the counter and stamp last_login_at.
-- Failure: count it; at p_max_attempts, lock for p_lockout_minutes and restart the count.
-- Returns the lockout end (NULL when not locked).
CREATE OR REPLACE FUNCTION auth_record_login_result(
    p_user_id bigint, p_success boolean, p_max_attempts int, p_lockout_minutes int)
RETURNS timestamptz
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_lockout_end timestamptz;
BEGIN
    IF p_success THEN
        UPDATE app_user
           SET failed_login_count = 0, lockout_end = NULL, last_login_at = now()
         WHERE id = p_user_id;
        RETURN NULL;
    END IF;

    UPDATE app_user
       SET failed_login_count = CASE WHEN failed_login_count + 1 >= p_max_attempts
                                     THEN 0 ELSE failed_login_count + 1 END,
           lockout_end        = CASE WHEN failed_login_count + 1 >= p_max_attempts
                                     THEN now() + make_interval(mins => p_lockout_minutes)
                                     ELSE lockout_end END
     WHERE id = p_user_id
    RETURNING lockout_end INTO v_lockout_end;

    RETURN CASE WHEN v_lockout_end > now() THEN v_lockout_end END;
END
$$;

-- Refresh-token lookup by hash. The app then continues inside a normal tenant session.
CREATE OR REPLACE FUNCTION auth_find_refresh_token(p_token_hash bytea)
RETURNS TABLE (
    token_id   bigint,
    tenant_id  bigint,
    user_id    bigint,
    expires_at timestamptz,
    revoked_at timestamptz)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT id, tenant_id, user_id, expires_at, revoked_at
    FROM refresh_token
    WHERE token_hash = p_token_hash
$$;

REVOKE EXECUTE ON FUNCTION auth_find_user(text) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION auth_record_login_result(bigint, boolean, int, int) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION auth_find_refresh_token(bytea) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION auth_find_user(text) TO gms_app;
GRANT EXECUTE ON FUNCTION auth_record_login_result(bigint, boolean, int, int) TO gms_app;
GRANT EXECUTE ON FUNCTION auth_find_refresh_token(bytea) TO gms_app;

