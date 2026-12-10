-- 003: session helpers and table-setup helpers.
--
-- The app sets these per transaction (set_config(..., true)) in IDbSession:
--   app.tenant_id, app.user_id, app.ip_address
-- After a transaction ends, a custom setting reads back as '' (not NULL) on that pooled
-- connection, so every reader uses NULLIF(..., '') before casting. A missing tenant gives NULL,
-- and "tenant_id = NULL" matches no rows: RLS fails closed.

CREATE OR REPLACE FUNCTION app_tenant_id() RETURNS bigint
LANGUAGE sql STABLE
AS $$ SELECT NULLIF(current_setting('app.tenant_id', true), '')::bigint $$;

CREATE OR REPLACE FUNCTION app_user_id() RETURNS bigint
LANGUAGE sql STABLE
AS $$ SELECT NULLIF(current_setting('app.user_id', true), '')::bigint $$;

CREATE OR REPLACE FUNCTION app_ip_address() RETURNS inet
LANGUAGE plpgsql STABLE
AS $$
BEGIN
    RETURN NULLIF(current_setting('app.ip_address', true), '')::inet;
EXCEPTION WHEN others THEN
    RETURN NULL; -- a malformed IP must never break the business write
END
$$;

GRANT EXECUTE ON FUNCTION app_tenant_id(), app_user_id(), app_ip_address() TO gms_app;

-- Standard RLS for a tenant-owned table (owner-only helper, used by later scripts).
CREATE OR REPLACE PROCEDURE apply_tenant_rls(p_table regclass)
LANGUAGE plpgsql
AS $$
BEGIN
    EXECUTE format('ALTER TABLE %s ENABLE ROW LEVEL SECURITY', p_table);
    EXECUTE format('ALTER TABLE %s FORCE ROW LEVEL SECURITY', p_table);
    EXECUTE format('DROP POLICY IF EXISTS tenant_isolation ON %s', p_table);
    EXECUTE format(
        'CREATE POLICY tenant_isolation ON %s
            USING (tenant_id = app_tenant_id())
            WITH CHECK (tenant_id = app_tenant_id())', p_table);
END
$$;

-- Attach the generic audit trigger (defined in 005). p_excluded: columns never written to
-- audit_log (secrets, noisy counters).
CREATE OR REPLACE PROCEDURE attach_audit(p_table regclass, p_excluded text[] DEFAULT '{}')
LANGUAGE plpgsql
AS $$
DECLARE
    v_args text;
BEGIN
    SELECT string_agg(quote_literal(c), ', ') INTO v_args FROM unnest(p_excluded) AS c;
    EXECUTE format('DROP TRIGGER IF EXISTS trg_audit ON %s', p_table);
    EXECUTE format(
        'CREATE TRIGGER trg_audit AFTER INSERT OR UPDATE OR DELETE ON %s
            FOR EACH ROW EXECUTE FUNCTION audit_trigger_fn(%s)', p_table, coalesce(v_args, ''));
END
$$;
