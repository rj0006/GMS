-- 011: gym core: plans, members, memberships, payments, attendance.
-- Foreign keys between tenant tables are composite (tenant_id, x_id), so a row can never point to another gym's row.

CREATE TABLE IF NOT EXISTS membership_plan (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id     bigint        NOT NULL REFERENCES tenant (id),
    name          citext        NOT NULL,
    duration_days int           NOT NULL CHECK (duration_days BETWEEN 1 AND 3660),
    price         numeric(18,2) NOT NULL CHECK (price >= 0),
    is_active     boolean       NOT NULL DEFAULT true,
    created_by    bigint,
    created_at    timestamptz   NOT NULL DEFAULT now(),
    modified_by   bigint,
    modified_at   timestamptz,
    UNIQUE (tenant_id, name),
    UNIQUE (tenant_id, id)
);

CALL apply_tenant_rls('membership_plan');
CALL attach_audit('membership_plan');
GRANT SELECT, INSERT, UPDATE ON membership_plan TO gms_app;

CREATE TABLE IF NOT EXISTS member_counter (
    tenant_id bigint PRIMARY KEY REFERENCES tenant (id),
    last_no   bigint NOT NULL DEFAULT 0
);

CALL apply_tenant_rls('member_counter');
GRANT SELECT, INSERT, UPDATE ON member_counter TO gms_app;

CREATE OR REPLACE FUNCTION next_member_no() RETURNS bigint
LANGUAGE sql
AS $$
    INSERT INTO member_counter (tenant_id, last_no) VALUES (app_tenant_id(), 1)
    ON CONFLICT (tenant_id) DO UPDATE SET last_no = member_counter.last_no + 1
    RETURNING last_no
$$;

REVOKE EXECUTE ON FUNCTION next_member_no() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION next_member_no() TO gms_app;

CREATE TABLE IF NOT EXISTS member (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id   bigint      NOT NULL REFERENCES tenant (id),
    member_no   bigint      NOT NULL,
    name        text        NOT NULL,
    mobile      varchar(15) NOT NULL,
    gender      varchar(1)  CHECK (gender IN ('M', 'F', 'O')),
    birth_date  date,
    email       citext,
    notes       text,
    join_date   date        NOT NULL DEFAULT current_date,
    is_active   boolean     NOT NULL DEFAULT true,
    created_by  bigint,
    created_at  timestamptz NOT NULL DEFAULT now(),
    modified_by bigint,
    modified_at timestamptz,
    UNIQUE (tenant_id, member_no),
    UNIQUE (tenant_id, mobile),
    UNIQUE (tenant_id, id)
);

CALL apply_tenant_rls('member');
CALL attach_audit('member');
GRANT SELECT, INSERT, UPDATE ON member TO gms_app;

CREATE TABLE IF NOT EXISTS membership (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id   bigint        NOT NULL REFERENCES tenant (id),
    member_id   bigint        NOT NULL,
    plan_id     bigint        NOT NULL,
    start_date  date          NOT NULL,
    end_date    date          NOT NULL,
    price       numeric(18,2) NOT NULL CHECK (price >= 0),
    discount    numeric(18,2) NOT NULL DEFAULT 0 CHECK (discount >= 0 AND discount <= price),
    status      varchar(10)   NOT NULL DEFAULT 'ACTIVE' CHECK (status IN ('ACTIVE', 'CANCELLED')),
    created_by  bigint,
    created_at  timestamptz   NOT NULL DEFAULT now(),
    modified_by bigint,
    modified_at timestamptz,
    CHECK (end_date >= start_date),
    UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, member_id) REFERENCES member (tenant_id, id),
    FOREIGN KEY (tenant_id, plan_id) REFERENCES membership_plan (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_membership_member ON membership (tenant_id, member_id, end_date DESC);
CALL apply_tenant_rls('membership');
CALL attach_audit('membership');
GRANT SELECT, INSERT, UPDATE ON membership TO gms_app;

CREATE TABLE IF NOT EXISTS payment (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id     bigint        NOT NULL REFERENCES tenant (id),
    receipt_no    bigint        NOT NULL,
    member_id     bigint        NOT NULL,
    membership_id bigint,
    paid_on       date          NOT NULL DEFAULT current_date,
    amount        numeric(18,2) NOT NULL CHECK (amount > 0),
    mode          varchar(6)    NOT NULL CHECK (mode IN ('CASH', 'UPI', 'CARD', 'BANK')),
    reference_no  text,
    notes         text,
    is_cancelled  boolean       NOT NULL DEFAULT false,
    created_by    bigint,
    created_at    timestamptz   NOT NULL DEFAULT now(),
    modified_by   bigint,
    modified_at   timestamptz,
    UNIQUE (tenant_id, receipt_no),
    UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, member_id) REFERENCES member (tenant_id, id),
    FOREIGN KEY (tenant_id, membership_id) REFERENCES membership (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_payment_date ON payment (tenant_id, paid_on DESC);
CREATE INDEX IF NOT EXISTS ix_payment_member ON payment (tenant_id, member_id);
CALL apply_tenant_rls('payment');
CALL attach_audit('payment');
GRANT SELECT, INSERT, UPDATE ON payment TO gms_app;

CREATE TABLE IF NOT EXISTS receipt_counter (
    tenant_id bigint PRIMARY KEY REFERENCES tenant (id),
    last_no   bigint NOT NULL DEFAULT 0
);

CALL apply_tenant_rls('receipt_counter');
GRANT SELECT, INSERT, UPDATE ON receipt_counter TO gms_app;

CREATE OR REPLACE FUNCTION next_receipt_no() RETURNS bigint
LANGUAGE sql
AS $$
    INSERT INTO receipt_counter (tenant_id, last_no) VALUES (app_tenant_id(), 1)
    ON CONFLICT (tenant_id) DO UPDATE SET last_no = receipt_counter.last_no + 1
    RETURNING last_no
$$;

REVOKE EXECUTE ON FUNCTION next_receipt_no() FROM PUBLIC;
GRANT EXECUTE ON FUNCTION next_receipt_no() TO gms_app;

CREATE TABLE IF NOT EXISTS attendance (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id  bigint      NOT NULL REFERENCES tenant (id),
    member_id  bigint      NOT NULL,
    check_in   timestamptz NOT NULL DEFAULT now(),
    created_by bigint,
    FOREIGN KEY (tenant_id, member_id) REFERENCES member (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_attendance_time ON attendance (tenant_id, check_in DESC);
CALL apply_tenant_rls('attendance');
GRANT SELECT, INSERT ON attendance TO gms_app;
