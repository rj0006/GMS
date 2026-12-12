-- 030: the client's meal log. Nutrient values are copied when the meal is logged, so later changes to the food list do not change history.

CREATE TABLE IF NOT EXISTS client_meal_log (
    id         bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id  bigint      NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    client_ref uuid,
    logged_on  date        NOT NULL,
    meal_name  text        NOT NULL,
    plan_id    bigint,
    created_at timestamptz NOT NULL DEFAULT now(),
    UNIQUE (client_id, client_ref),
    UNIQUE (client_id, id)
);

CREATE INDEX IF NOT EXISTS ix_client_meal_log_day ON client_meal_log (client_id, logged_on DESC);
CALL apply_client_rls('client_meal_log');
GRANT SELECT, INSERT, DELETE ON client_meal_log TO gms_app;

CREATE TABLE IF NOT EXISTS client_meal_item (
    id        bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    client_id bigint       NOT NULL REFERENCES client (id) ON DELETE CASCADE,
    meal_id   bigint       NOT NULL,
    food_id   bigint       REFERENCES food (id),
    name      text         NOT NULL,
    servings  numeric(5,1) NOT NULL CHECK (servings > 0 AND servings <= 50),
    kcal      numeric(7,1) NOT NULL CHECK (kcal >= 0),
    protein_g numeric(6,1) NOT NULL DEFAULT 0 CHECK (protein_g >= 0),
    carbs_g   numeric(6,1) NOT NULL DEFAULT 0 CHECK (carbs_g >= 0),
    fat_g     numeric(6,1) NOT NULL DEFAULT 0 CHECK (fat_g >= 0),
    FOREIGN KEY (client_id, meal_id) REFERENCES client_meal_log (client_id, id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_client_meal_item_meal ON client_meal_item (client_id, meal_id);
CALL apply_client_rls('client_meal_item');
GRANT SELECT, INSERT ON client_meal_item TO gms_app;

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
            FROM (SELECT * FROM client_measurement WHERE client_id = v_client ORDER BY measured_on DESC LIMIT 10) x), '[]'::jsonb),
        'meals', coalesce((
            SELECT jsonb_agg(jsonb_build_object('day', d.logged_on, 'kcal', round(d.kcal), 'proteinG', round(d.p, 1)) ORDER BY d.logged_on DESC)
            FROM (SELECT l.logged_on, sum(i.kcal) AS kcal, sum(i.protein_g) AS p
                  FROM client_meal_log l JOIN client_meal_item i ON i.client_id = l.client_id AND i.meal_id = l.id
                  WHERE l.client_id = v_client AND l.logged_on >= current_date - 7
                  GROUP BY l.logged_on) d), '[]'::jsonb));
END
$$;
