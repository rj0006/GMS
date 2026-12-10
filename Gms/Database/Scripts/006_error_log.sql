-- 006: unhandled-exception log, written by the global exception filter.
-- gms_app has no table access; it can only call log_error().

CREATE TABLE IF NOT EXISTS error_log (
    id               bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    ref_code         varchar(16) NOT NULL,
    tenant_id        bigint,
    user_id          bigint,
    http_method      varchar(10),
    path             text,
    message          text,
    exception_detail text,
    ip_address       inet,
    user_agent       text,
    logged_at        timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS ix_error_log_ref_code  ON error_log (ref_code);
CREATE INDEX IF NOT EXISTS ix_error_log_logged_at ON error_log (logged_at DESC);

REVOKE ALL ON error_log FROM gms_app;

CREATE OR REPLACE FUNCTION log_error(
    p_ref_code         text,
    p_tenant_id        bigint,
    p_user_id          bigint,
    p_http_method      text,
    p_path             text,
    p_message          text,
    p_exception_detail text,
    p_ip_address       text,
    p_user_agent       text)
RETURNS void
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_ip inet;
BEGIN
    BEGIN
        v_ip := NULLIF(p_ip_address, '')::inet;
    EXCEPTION WHEN others THEN
        v_ip := NULL;
    END;

    INSERT INTO error_log (ref_code, tenant_id, user_id, http_method, path, message,
                           exception_detail, ip_address, user_agent)
    VALUES (left(p_ref_code, 16), p_tenant_id, p_user_id, left(p_http_method, 10), p_path,
            p_message, p_exception_detail, v_ip, left(p_user_agent, 500));
END
$$;

REVOKE EXECUTE ON FUNCTION log_error(text, bigint, bigint, text, text, text, text, text, text) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION log_error(text, bigint, bigint, text, text, text, text, text, text) TO gms_app;
