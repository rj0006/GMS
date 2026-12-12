-- 016: default roles for every gym: Owner, Manager, Front Desk, Trainer, Sales.
-- Later scripts add rows to default_role_permission and call apply_default_roles for all gyms.
-- A role of a gym that already has a row for a module is never changed.

CREATE TABLE IF NOT EXISTS default_role_permission (
    role_name  text    NOT NULL,
    module_id  int     NOT NULL REFERENCES module (id),
    can_view   boolean NOT NULL DEFAULT false,
    can_add    boolean NOT NULL DEFAULT false,
    can_edit   boolean NOT NULL DEFAULT false,
    can_delete boolean NOT NULL DEFAULT false,
    can_export boolean NOT NULL DEFAULT false,
    can_print  boolean NOT NULL DEFAULT false,
    PRIMARY KEY (role_name, module_id)
);

INSERT INTO default_role_permission (role_name, module_id, can_view, can_add, can_edit, can_delete, can_export, can_print) VALUES
    ('Manager',    1,  true, false, false, false, false, false),
    ('Manager',    3,  true, false, false, false, false, false),
    ('Manager',    10, true, true,  true,  false, true,  true),
    ('Manager',    11, true, true,  true,  false, false, false),
    ('Manager',    12, true, true,  true,  false, true,  true),
    ('Manager',    13, true, true,  true,  false, true,  false),
    ('Front Desk', 1,  true, false, false, false, false, false),
    ('Front Desk', 10, true, true,  true,  false, false, false),
    ('Front Desk', 11, true, false, false, false, false, false),
    ('Front Desk', 12, true, true,  false, false, false, true),
    ('Front Desk', 13, true, true,  false, false, false, false),
    ('Trainer',    1,  true, false, false, false, false, false),
    ('Trainer',    10, true, false, false, false, false, false),
    ('Trainer',    13, true, true,  false, false, false, false),
    ('Sales',      1,  true, false, false, false, false, false),
    ('Sales',      10, true, true,  false, false, false, false),
    ('Sales',      11, true, false, false, false, false, false)
ON CONFLICT (role_name, module_id) DO NOTHING;

CREATE OR REPLACE FUNCTION apply_default_roles(p_tenant_id bigint) RETURNS void
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
BEGIN
    INSERT INTO role (tenant_id, name, description)
    SELECT p_tenant_id, r.name, r.description
    FROM (VALUES ('Manager',    'Runs the gym day to day'),
                 ('Front Desk', 'Members, attendance and payments'),
                 ('Trainer',    'Works with assigned members'),
                 ('Sales',      'Enquiries and new members')) AS r (name, description)
    ON CONFLICT (tenant_id, name) DO NOTHING;

    INSERT INTO role_permission (tenant_id, role_id, module_id, can_view, can_add, can_edit, can_delete, can_export, can_print)
    SELECT p_tenant_id, r.id, d.module_id, d.can_view, d.can_add, d.can_edit, d.can_delete, d.can_export, d.can_print
    FROM default_role_permission d
    JOIN role r ON r.tenant_id = p_tenant_id AND r.name = d.role_name
    ON CONFLICT (role_id, module_id) DO NOTHING;
END
$$;

CREATE OR REPLACE FUNCTION seed_tenant_defaults(p_tenant_id bigint) RETURNS void
LANGUAGE sql
SET search_path = public, pg_temp
AS $$
    SELECT apply_default_roles(p_tenant_id)
$$;

CREATE OR REPLACE FUNCTION apply_default_roles_to_all_gyms() RETURNS void
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_tenant_id bigint;
BEGIN
    FOR v_tenant_id IN SELECT id FROM tenant LOOP
        PERFORM set_config('app.tenant_id', v_tenant_id::text, true);
        PERFORM apply_default_roles(v_tenant_id);
    END LOOP;
END
$$;

REVOKE EXECUTE ON FUNCTION apply_default_roles(bigint) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION apply_default_roles_to_all_gyms() FROM PUBLIC;

UPDATE role SET name = 'Owner', description = 'Full access to everything' WHERE is_system AND name = 'Admin';

CREATE OR REPLACE FUNCTION signup_create_tenant(
    p_gym_name      text,
    p_contact_name  text,
    p_mobile        text,
    p_email         text,
    p_password_hash text)
RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_tenant_id bigint;
    v_role_id   bigint;
BEGIN
    IF EXISTS (SELECT 1 FROM app_user WHERE login = p_email::citext) THEN
        RAISE EXCEPTION 'This email is already registered. Please sign in.' USING ERRCODE = 'P0001';
    END IF;

    INSERT INTO tenant (code, name)
    VALUES (substr(replace(gen_random_uuid()::text, '-', ''), 1, 12), p_gym_name)
    RETURNING id INTO v_tenant_id;

    PERFORM set_config('app.tenant_id', v_tenant_id::text, true);

    INSERT INTO company_profile (tenant_id, display_name, phone, email)
    VALUES (v_tenant_id, p_gym_name, p_mobile, p_email);

    INSERT INTO role (tenant_id, name, description, is_system)
    VALUES (v_tenant_id, 'Owner', 'Full access to everything', true)
    RETURNING id INTO v_role_id;

    INSERT INTO app_user (tenant_id, login, email, mobile, display_name, password_hash, role_id)
    VALUES (v_tenant_id, p_email, p_email, p_mobile, p_contact_name, p_password_hash, v_role_id);

    PERFORM seed_tenant_defaults(v_tenant_id);
    RETURN v_tenant_id;
END
$$;

SELECT apply_default_roles_to_all_gyms();
