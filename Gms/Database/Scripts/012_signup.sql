-- 012: gym registration (runs before any tenant is known, so it is SECURITY DEFINER) and default roles.
-- Needs an owner role that skips RLS (postgres), as the functions in 009.

CREATE OR REPLACE FUNCTION seed_tenant_defaults(p_tenant_id bigint) RETURNS void
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_role_id bigint;
BEGIN
    INSERT INTO role (tenant_id, name, description)
    VALUES (p_tenant_id, 'Front Desk', 'Members, attendance and payments')
    ON CONFLICT (tenant_id, name) DO NOTHING;

    SELECT id INTO v_role_id FROM role WHERE tenant_id = p_tenant_id AND name = 'Front Desk';

    INSERT INTO role_permission (tenant_id, role_id, module_id, can_view, can_add, can_edit, can_delete, can_export, can_print)
    VALUES (p_tenant_id, v_role_id, 1,  true, false, false, false, false, false),
           (p_tenant_id, v_role_id, 10, true, true,  true,  false, false, false),
           (p_tenant_id, v_role_id, 11, true, false, false, false, false, false),
           (p_tenant_id, v_role_id, 12, true, true,  false, false, false, true),
           (p_tenant_id, v_role_id, 13, true, true,  false, false, false, false)
    ON CONFLICT (role_id, module_id) DO NOTHING;
END
$$;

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
    VALUES (v_tenant_id, 'Admin', 'Full access to everything', true)
    RETURNING id INTO v_role_id;

    INSERT INTO app_user (tenant_id, login, email, mobile, display_name, password_hash, role_id)
    VALUES (v_tenant_id, p_email, p_email, p_mobile, p_contact_name, p_password_hash, v_role_id);

    PERFORM seed_tenant_defaults(v_tenant_id);
    RETURN v_tenant_id;
END
$$;

REVOKE EXECUTE ON FUNCTION seed_tenant_defaults(bigint) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION signup_create_tenant(text, text, text, text, text) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION signup_create_tenant(text, text, text, text, text) TO gms_app;
