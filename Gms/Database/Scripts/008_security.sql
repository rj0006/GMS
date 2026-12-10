-- 008: roles, users, permissions, refresh tokens.
--
-- Cross-tenant safety: foreign keys between tenant-owned tables are composite
-- (tenant_id, x_id) -> (tenant_id, id). FK checks ignore RLS, so a plain FK would let a row in
-- tenant A point at a role of tenant B if a wrong id slipped through.

CREATE TABLE IF NOT EXISTS role (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id   bigint      NOT NULL REFERENCES tenant (id),
    name        citext      NOT NULL,
    description text,
    is_system   boolean     NOT NULL DEFAULT false, -- the built-in Admin role: always all permissions
    is_active   boolean     NOT NULL DEFAULT true,
    created_by  bigint,
    created_at  timestamptz NOT NULL DEFAULT now(),
    modified_by bigint,
    modified_at timestamptz,
    UNIQUE (tenant_id, name),
    UNIQUE (tenant_id, id)
);

CALL apply_tenant_rls('role');
CALL attach_audit('role');
GRANT SELECT, INSERT, UPDATE, DELETE ON role TO gms_app;

-- login is globally unique across tenants (login happens before the tenant is known).
CREATE TABLE IF NOT EXISTS app_user (
    id                 bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id          bigint      NOT NULL REFERENCES tenant (id),
    login              citext      NOT NULL UNIQUE,
    email              citext,
    mobile             varchar(15),
    display_name       text        NOT NULL,
    password_hash      text        NOT NULL,
    role_id            bigint      NOT NULL,
    culture            text        NOT NULL DEFAULT 'en-IN',
    is_active          boolean     NOT NULL DEFAULT true,
    failed_login_count int         NOT NULL DEFAULT 0,
    lockout_end        timestamptz,
    last_login_at      timestamptz,
    security_stamp     uuid        NOT NULL DEFAULT gen_random_uuid(), -- rotate to log the user out everywhere
    created_by         bigint,
    created_at         timestamptz NOT NULL DEFAULT now(),
    modified_by        bigint,
    modified_at        timestamptz,
    UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, role_id) REFERENCES role (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_app_user_tenant_role ON app_user (tenant_id, role_id);

CALL apply_tenant_rls('app_user');
CALL attach_audit('app_user', ARRAY['password_hash', 'security_stamp', 'failed_login_count',
                                    'lockout_end', 'last_login_at']);
GRANT SELECT, INSERT, UPDATE ON app_user TO gms_app; -- users are deactivated, never deleted

CREATE TABLE IF NOT EXISTS role_permission (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id   bigint      NOT NULL,
    role_id     bigint      NOT NULL,
    module_id   int         NOT NULL REFERENCES module (id),
    can_view    boolean     NOT NULL DEFAULT false,
    can_add     boolean     NOT NULL DEFAULT false,
    can_edit    boolean     NOT NULL DEFAULT false,
    can_delete  boolean     NOT NULL DEFAULT false,
    can_export  boolean     NOT NULL DEFAULT false,
    can_print   boolean     NOT NULL DEFAULT false,
    created_by  bigint,
    created_at  timestamptz NOT NULL DEFAULT now(),
    modified_by bigint,
    modified_at timestamptz,
    UNIQUE (role_id, module_id),
    FOREIGN KEY (tenant_id, role_id) REFERENCES role (tenant_id, id) ON DELETE CASCADE
);

CALL apply_tenant_rls('role_permission');
CALL attach_audit('role_permission');
GRANT SELECT, INSERT, UPDATE, DELETE ON role_permission TO gms_app;

-- Per-user overrides on top of the role. NULL = inherit from role.
CREATE TABLE IF NOT EXISTS user_permission (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id   bigint      NOT NULL,
    user_id     bigint      NOT NULL,
    module_id   int         NOT NULL REFERENCES module (id),
    can_view    boolean,
    can_add     boolean,
    can_edit    boolean,
    can_delete  boolean,
    can_export  boolean,
    can_print   boolean,
    created_by  bigint,
    created_at  timestamptz NOT NULL DEFAULT now(),
    modified_by bigint,
    modified_at timestamptz,
    UNIQUE (user_id, module_id),
    FOREIGN KEY (tenant_id, user_id) REFERENCES app_user (tenant_id, id)
);

CALL apply_tenant_rls('user_permission');
CALL attach_audit('user_permission');
GRANT SELECT, INSERT, UPDATE, DELETE ON user_permission TO gms_app;

-- JWT refresh tokens (mobile/API). Only a SHA-256 hash of the token is stored.
-- Rotated on every use; a reused (already revoked) token revokes the user's whole family.
-- Not audited: pure session data.
CREATE TABLE IF NOT EXISTS refresh_token (
    id             bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id      bigint      NOT NULL,
    user_id        bigint      NOT NULL,
    token_hash     bytea       NOT NULL UNIQUE,
    expires_at     timestamptz NOT NULL,
    revoked_at     timestamptz,
    replaced_by_id bigint      REFERENCES refresh_token (id),
    created_ip     inet,
    user_agent     text,
    created_by     bigint,
    created_at     timestamptz NOT NULL DEFAULT now(),
    modified_by    bigint,
    modified_at    timestamptz,
    FOREIGN KEY (tenant_id, user_id) REFERENCES app_user (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_refresh_token_user ON refresh_token (tenant_id, user_id) WHERE revoked_at IS NULL;

CALL apply_tenant_rls('refresh_token');
GRANT SELECT, INSERT, UPDATE ON refresh_token TO gms_app;
