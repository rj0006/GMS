-- 002: application role.
--
-- gms_app is the role the web app connects with. It must NOT be superuser, table owner or
-- BYPASSRLS, otherwise Row-Level Security is skipped. The password is set by hand, never here:
--     ALTER ROLE gms_app WITH PASSWORD '...';
-- Table/function grants are given explicitly in each script, next to the object.

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'gms_app') THEN
        CREATE ROLE gms_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOBYPASSRLS NOREPLICATION;
    END IF;
END
$$;

DO $$
BEGIN
    EXECUTE format('GRANT CONNECT ON DATABASE %I TO gms_app', current_database());
END
$$;

-- Nobody but the owner creates objects in public.
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO gms_app;

-- PostgreSQL grants EXECUTE on new functions to PUBLIC by default. Turn that off for functions
-- created by the role running these scripts; each script grants EXECUTE to gms_app explicitly.
ALTER DEFAULT PRIVILEGES REVOKE EXECUTE ON FUNCTIONS FROM PUBLIC;
