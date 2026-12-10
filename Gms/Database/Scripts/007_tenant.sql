-- 007: tenant (one gym business) and its profile.

CREATE TABLE IF NOT EXISTS tenant (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    code       citext      NOT NULL UNIQUE,
    name       text        NOT NULL,
    is_active  boolean     NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now()
);

ALTER TABLE tenant ENABLE ROW LEVEL SECURITY;
ALTER TABLE tenant FORCE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS tenant_isolation ON tenant;
CREATE POLICY tenant_isolation ON tenant
    USING (id = app_tenant_id())
    WITH CHECK (id = app_tenant_id());

GRANT SELECT ON tenant TO gms_app;
CALL attach_audit('tenant');

CREATE TABLE IF NOT EXISTS company_profile (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id     bigint      NOT NULL UNIQUE REFERENCES tenant (id),
    display_name  text        NOT NULL,
    phone         varchar(20),
    email         citext,
    address       text,
    city          text,
    time_zone     text        NOT NULL DEFAULT 'Asia/Kolkata',
    culture       text        NOT NULL DEFAULT 'en-IN',
    created_by    bigint,
    created_at    timestamptz NOT NULL DEFAULT now(),
    modified_by   bigint,
    modified_at   timestamptz
);

CALL apply_tenant_rls('company_profile');
CALL attach_audit('company_profile');
GRANT SELECT, INSERT, UPDATE ON company_profile TO gms_app;
