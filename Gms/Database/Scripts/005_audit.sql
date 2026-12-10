-- 005: audit trail. One generic trigger function, attached to every business table
-- with CALL attach_audit('table', ARRAY['excluded_col', ...]).

-- PK includes changed_at so the table can be range-partitioned by month later.
CREATE TABLE IF NOT EXISTS audit_log (
    id          bigint GENERATED ALWAYS AS IDENTITY,
    tenant_id   bigint      NOT NULL,
    table_name  text        NOT NULL,
    record_id   bigint      NOT NULL,
    action      char(1)     NOT NULL CHECK (action IN ('I', 'U', 'D')),
    old_values  jsonb,
    new_values  jsonb,
    changed_by  bigint,
    changed_at  timestamptz NOT NULL DEFAULT now(),
    ip_address  inet,
    PRIMARY KEY (id, changed_at)
);

CREATE INDEX IF NOT EXISTS ix_audit_log_record
    ON audit_log (tenant_id, table_name, record_id, changed_at DESC);

-- gms_app may only read its own tenant's history. Rows are written only by the SECURITY DEFINER
-- trigger function. RLS is enabled but not FORCEd here: the trigger runs as the table owner, and a
-- forced policy would also filter the owner's inserts.
ALTER TABLE audit_log ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON audit_log;
CREATE POLICY tenant_isolation ON audit_log FOR SELECT
    USING (tenant_id = app_tenant_id());

REVOKE ALL ON audit_log FROM gms_app;
GRANT SELECT ON audit_log TO gms_app;

-- TG_ARGV = column names to leave out (secrets / noisy fields).
-- UPDATE stores only the changed fields; modified_at/modified_by alone do not count as a change.
-- Every audited table must have a bigint "id"; tenant_id comes from the row (the tenant table
-- itself uses its id).
CREATE OR REPLACE FUNCTION audit_trigger_fn() RETURNS trigger
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_excluded text[] := coalesce(TG_ARGV, '{}'::text[]);
    v_row      jsonb;
    v_old      jsonb;
    v_new      jsonb;
    v_tenant   bigint;
BEGIN
    IF TG_OP = 'INSERT' THEN
        v_row := to_jsonb(NEW);
        v_new := v_row - v_excluded;
    ELSIF TG_OP = 'DELETE' THEN
        v_row := to_jsonb(OLD);
        v_old := v_row - v_excluded;
    ELSE
        v_row := to_jsonb(NEW);
        v_old := to_jsonb(OLD) - v_excluded;
        v_new := v_row - v_excluded;

        SELECT jsonb_object_agg(n.key, n.value) INTO v_new
        FROM jsonb_each(v_new) AS n
        WHERE n.key NOT IN ('modified_at', 'modified_by')
          AND (v_old -> n.key) IS DISTINCT FROM n.value;

        IF v_new IS NULL THEN
            RETURN NULL; -- nothing meaningful changed
        END IF;

        SELECT jsonb_object_agg(o.key, o.value) INTO v_old
        FROM jsonb_each(v_old) AS o
        WHERE v_new ? o.key;
    END IF;

    v_tenant := CASE WHEN TG_TABLE_NAME = 'tenant'
                     THEN (v_row ->> 'id')::bigint
                     ELSE (v_row ->> 'tenant_id')::bigint END;

    INSERT INTO audit_log (tenant_id, table_name, record_id, action,
                           old_values, new_values, changed_by, ip_address)
    VALUES (v_tenant, TG_TABLE_NAME, (v_row ->> 'id')::bigint, left(TG_OP, 1),
            v_old, v_new, app_user_id(), app_ip_address());

    RETURN NULL;
END
$$;
