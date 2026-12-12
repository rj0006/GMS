-- 027: the client's workout history. Isolated by app.client_id.

CREATE TABLE IF NOT EXISTS client_workout_log (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id    bigint      NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    client_ref   uuid,
    logged_on    date        NOT NULL,
    day_name     text,
    plan_id      bigint,
    duration_min int         CHECK (duration_min BETWEEN 1 AND 600),
    notes        text,
    created_at   timestamptz NOT NULL DEFAULT now(),
    UNIQUE (client_id, client_ref),
    UNIQUE (client_id, id)
);

CREATE INDEX IF NOT EXISTS ix_client_workout_log_day ON client_workout_log (client_id, logged_on DESC);
CALL apply_client_rls('client_workout_log');
GRANT SELECT, INSERT, DELETE ON client_workout_log TO gms_app;

CREATE TABLE IF NOT EXISTS client_set_log (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id    bigint      NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    workout_id   bigint      NOT NULL,
    exercise_id  bigint      NOT NULL REFERENCES exercise (id),
    set_no       smallint    NOT NULL CHECK (set_no BETWEEN 1 AND 50),
    reps         smallint    CHECK (reps BETWEEN 1 AND 500),
    weight_kg    numeric(6,2) CHECK (weight_kg BETWEEN 0 AND 1000),
    duration_sec int         CHECK (duration_sec BETWEEN 1 AND 14400),
    FOREIGN KEY (client_id, workout_id) REFERENCES client_workout_log (client_id, id) ON DELETE CASCADE,
    CHECK (reps IS NOT NULL OR duration_sec IS NOT NULL)
);

CREATE INDEX IF NOT EXISTS ix_client_set_log_workout ON client_set_log (client_id, workout_id);
CREATE INDEX IF NOT EXISTS ix_client_set_log_exercise ON client_set_log (client_id, exercise_id);
CALL apply_client_rls('client_set_log');
GRANT SELECT, INSERT ON client_set_log TO gms_app;

-- What a gym may see: only for an active member who agreed to share (client_gym_consent) in that gym.
CREATE OR REPLACE FUNCTION gym_member_progress(p_tenant_id bigint, p_member_id bigint) RETURNS jsonb
LANGUAGE plpgsql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_client bigint;
BEGIN
    SELECT m.client_id INTO v_client FROM member m
    WHERE m.tenant_id = p_tenant_id AND m.id = p_member_id AND m.is_active;
    IF v_client IS NULL THEN
        RETURN jsonb_build_object('shared', false, 'reason', 'NOT_LINKED');
    END IF;
    IF NOT EXISTS (SELECT 1 FROM client_gym_consent c WHERE c.client_id = v_client AND c.tenant_id = p_tenant_id AND c.share_data) THEN
        RETURN jsonb_build_object('shared', false, 'reason', 'NO_CONSENT');
    END IF;

    RETURN jsonb_build_object(
        'shared', true,
        'workouts', coalesce((
            SELECT jsonb_agg(jsonb_build_object('id', w.id, 'loggedOn', w.logged_on, 'dayName', w.day_name, 'durationMin', w.duration_min,
                   'sets', (SELECT count(*) FROM client_set_log s WHERE s.client_id = w.client_id AND s.workout_id = w.id)) ORDER BY w.logged_on DESC, w.id DESC)
            FROM (SELECT * FROM client_workout_log WHERE client_id = v_client ORDER BY logged_on DESC, id DESC LIMIT 10) w), '[]'::jsonb),
        'measurements', coalesce((
            SELECT jsonb_agg(jsonb_build_object('measuredOn', x.measured_on, 'weightKg', x.weight_kg, 'waistCm', x.waist_cm,
                   'bodyFatPct', x.body_fat_pct) ORDER BY x.measured_on DESC)
            FROM (SELECT * FROM client_measurement WHERE client_id = v_client ORDER BY measured_on DESC LIMIT 10) x), '[]'::jsonb));
END
$$;

REVOKE EXECUTE ON FUNCTION gym_member_progress(bigint, bigint) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION gym_member_progress(bigint, bigint) TO gms_app;
