-- 000: bookkeeping table for Database/run_scripts.sh.
-- Owner-only. The application role (gms_app) gets no access.

CREATE TABLE IF NOT EXISTS schema_version (
    script_name text PRIMARY KEY,
    checksum    text NOT NULL,
    applied_at  timestamptz NOT NULL DEFAULT now()
);
