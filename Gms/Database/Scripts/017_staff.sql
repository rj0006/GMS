-- 017: staff profiles and staff attendance (QR scan and manual).

ALTER TABLE company_profile ADD COLUMN IF NOT EXISTS staff_qr_token text NOT NULL DEFAULT replace(gen_random_uuid()::text, '-', '');

INSERT INTO module (id, code, name, sort_order) VALUES
    (20, 'staff',            'Staff',            90),
    (21, 'staff_attendance', 'Staff Attendance', 95)
ON CONFLICT (id) DO NOTHING;

CREATE TABLE IF NOT EXISTS staff (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id     bigint        NOT NULL REFERENCES tenant (id),
    name          text          NOT NULL,
    mobile        varchar(15)   NOT NULL,
    designation   varchar(30)   NOT NULL,
    salary_type   varchar(8)    CHECK (salary_type IN ('MONTHLY', 'DAILY', 'HOURLY')),
    salary_amount numeric(18,2) CHECK (salary_amount >= 0),
    shift_start   time,
    shift_end     time,
    join_date     date          NOT NULL DEFAULT current_date,
    user_id       bigint,
    is_active     boolean       NOT NULL DEFAULT true,
    created_by    bigint,
    created_at    timestamptz   NOT NULL DEFAULT now(),
    modified_by   bigint,
    modified_at   timestamptz,
    UNIQUE (tenant_id, id),
    UNIQUE (tenant_id, mobile),
    UNIQUE (tenant_id, user_id),
    FOREIGN KEY (tenant_id, user_id) REFERENCES app_user (tenant_id, id)
);

CALL apply_tenant_rls('staff');
CALL attach_audit('staff');
GRANT SELECT, INSERT, UPDATE ON staff TO gms_app;

CREATE TABLE IF NOT EXISTS staff_attendance (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id     bigint      NOT NULL REFERENCES tenant (id),
    staff_id      bigint      NOT NULL,
    work_date     date        NOT NULL,
    check_in      timestamptz NOT NULL,
    check_out     timestamptz,
    late_minutes  int         NOT NULL DEFAULT 0,
    method        varchar(6)  NOT NULL CHECK (method IN ('QR', 'MANUAL')),
    note          text,
    created_by    bigint,
    created_at    timestamptz NOT NULL DEFAULT now(),
    modified_by   bigint,
    modified_at   timestamptz,
    CHECK (check_out IS NULL OR check_out >= check_in),
    UNIQUE (tenant_id, staff_id, work_date),
    FOREIGN KEY (tenant_id, staff_id) REFERENCES staff (tenant_id, id)
);

CALL apply_tenant_rls('staff_attendance');
CALL attach_audit('staff_attendance');
GRANT SELECT, INSERT, UPDATE ON staff_attendance TO gms_app;

INSERT INTO menu_item (id, parent_id, title, icon, url, module_id, sort_order) VALUES
    (5,  NULL, 'Staff',            'bi-person-badge', NULL,               NULL, 50),
    (51, 5,    'Staff List',       'bi-people',       '/Staff',           20,   10),
    (52, 5,    'Staff Attendance', 'bi-clock-history', '/StaffAttendance', 21,   20)
ON CONFLICT (id) DO NOTHING;

INSERT INTO default_role_permission (role_name, module_id, can_view, can_add, can_edit, can_delete, can_export, can_print) VALUES
    ('Manager',    20, true, true,  true,  false, true,  false),
    ('Manager',    21, true, true,  true,  false, true,  false),
    ('Front Desk', 21, true, true,  false, false, false, false)
ON CONFLICT (role_name, module_id) DO NOTHING;

SELECT apply_default_roles_to_all_gyms();
