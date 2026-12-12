-- 024: the client's own measurements, water and reminders. Isolated by app.client_id.

CREATE TABLE IF NOT EXISTS client_measurement (
    id            bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id     bigint      NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    measured_on   date        NOT NULL,
    weight_kg     numeric(5,1) CHECK (weight_kg BETWEEN 20 AND 400),
    waist_cm      numeric(4,1) CHECK (waist_cm BETWEEN 20 AND 300),
    chest_cm      numeric(4,1) CHECK (chest_cm BETWEEN 20 AND 300),
    hip_cm        numeric(4,1) CHECK (hip_cm BETWEEN 20 AND 300),
    arm_cm        numeric(4,1) CHECK (arm_cm BETWEEN 10 AND 100),
    thigh_cm      numeric(4,1) CHECK (thigh_cm BETWEEN 10 AND 150),
    body_fat_pct  numeric(4,1) CHECK (body_fat_pct BETWEEN 2 AND 70),
    created_at    timestamptz NOT NULL DEFAULT now(),
    modified_at   timestamptz,
    UNIQUE (client_id, measured_on),
    CHECK (coalesce(weight_kg, waist_cm, chest_cm, hip_cm, arm_cm, thigh_cm, body_fat_pct) IS NOT NULL)
);

CALL apply_client_rls('client_measurement');
GRANT SELECT, INSERT, UPDATE, DELETE ON client_measurement TO gms_app;

CREATE TABLE IF NOT EXISTS client_water_day (
    client_id bigint NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    day       date   NOT NULL,
    ml        int    NOT NULL DEFAULT 0 CHECK (ml BETWEEN 0 AND 10000),
    PRIMARY KEY (client_id, day)
);

CALL apply_client_rls('client_water_day');
GRANT SELECT, INSERT, UPDATE ON client_water_day TO gms_app;

-- The app schedules these as local notifications; the server keeps them so a new phone gets the same list.
CREATE TABLE IF NOT EXISTS client_reminder (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id   bigint      NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    kind        varchar(12) NOT NULL CHECK (kind IN ('WATER', 'MEAL', 'SUPPLEMENT', 'WORKOUT', 'MEASUREMENT')),
    label       text,
    time_of_day time        NOT NULL,
    days_mask   smallint    NOT NULL DEFAULT 127 CHECK (days_mask BETWEEN 1 AND 127),
    enabled     boolean     NOT NULL DEFAULT true,
    created_at  timestamptz NOT NULL DEFAULT now(),
    modified_at timestamptz
);

CREATE INDEX IF NOT EXISTS ix_client_reminder_client ON client_reminder (client_id);
CALL apply_client_rls('client_reminder');
GRANT SELECT, INSERT, UPDATE, DELETE ON client_reminder TO gms_app;
