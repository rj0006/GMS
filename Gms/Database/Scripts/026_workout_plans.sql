-- 026: workout templates and member plans. A plan is a template (member_id empty) or one member's own copy.
-- The functions below are SECURITY DEFINER and take the gym id from the caller (always the signed-in user's claim).

ALTER TABLE exercise ADD COLUMN IF NOT EXISTS is_timed boolean NOT NULL DEFAULT false;
UPDATE exercise SET is_timed = true WHERE slot = 'CARDIO' OR code IN ('PLANK', 'SIDE_PLANK', 'FARMER_CARRY', 'SLED_PUSH', 'MOUNTAIN_CLIMBER');

DROP FUNCTION IF EXISTS exercise_list(bigint, text, text, text);
CREATE FUNCTION exercise_list(p_tenant_id bigint, p_search text, p_muscle text, p_slot text)
RETURNS TABLE (
    id           bigint,
    code         text,
    name         text,
    muscle_group text,
    slot         text,
    level        text,
    is_compound  boolean,
    is_timed     boolean,
    cues         text,
    video_url    text,
    equipment    text,
    available    boolean)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    WITH gym AS (SELECT gym_equipment_ids(p_tenant_id) AS ids),
    opts AS (
        SELECT ee.exercise_id, ee.option_no, string_agg(t.name, ' + ' ORDER BY t.name) AS label,
               bool_and(ee.equipment_type_id = ANY (coalesce((SELECT ids FROM gym), '{}'::bigint[]))) AS all_present
        FROM exercise_equipment ee JOIN equipment_type t ON t.id = ee.equipment_type_id
        GROUP BY ee.exercise_id, ee.option_no)
    SELECT e.id, e.code, e.name, e.muscle_group, e.slot, e.level, e.is_compound, e.is_timed, e.cues, e.video_url,
           coalesce((SELECT string_agg(o.label, ' or ' ORDER BY o.option_no) FROM opts o WHERE o.exercise_id = e.id), 'No equipment'),
           CASE WHEN p_tenant_id IS NULL OR (SELECT ids FROM gym) IS NULL THEN true
                WHEN NOT EXISTS (SELECT 1 FROM opts o WHERE o.exercise_id = e.id) THEN true
                ELSE EXISTS (SELECT 1 FROM opts o WHERE o.exercise_id = e.id AND o.all_present) END
    FROM exercise e
    WHERE e.is_active
      AND (p_muscle IS NULL OR e.muscle_group = p_muscle)
      AND (p_slot IS NULL OR e.slot = p_slot)
      AND (p_search IS NULL OR e.name ILIKE '%' || p_search || '%')
    ORDER BY e.muscle_group, e.name
$$;

REVOKE EXECUTE ON FUNCTION exercise_list(bigint, text, text, text) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION exercise_list(bigint, text, text, text) TO gms_app;

INSERT INTO module (id, code, name, sort_order) VALUES (24, 'workout_plans', 'Workout Plans', 110)
ON CONFLICT (id) DO NOTHING;

CREATE TABLE IF NOT EXISTS workout_plan (
    id             bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id      bigint      NOT NULL REFERENCES tenant (id),
    name           text        NOT NULL,
    goal           varchar(15) CHECK (goal IN ('FAT_LOSS', 'MUSCLE_GAIN', 'STRENGTH', 'GENERAL_FITNESS')),
    level          varchar(12) NOT NULL CHECK (level IN ('BEGINNER', 'INTERMEDIATE', 'ADVANCED')),
    days_per_week  int         NOT NULL CHECK (days_per_week BETWEEN 1 AND 7),
    member_id      bigint,
    status         varchar(8)  NOT NULL DEFAULT 'ACTIVE' CHECK (status IN ('ACTIVE', 'ARCHIVED')),
    source         varchar(7)  NOT NULL DEFAULT 'TRAINER' CHECK (source IN ('TRAINER', 'CLIENT')),
    started_on     date        NOT NULL DEFAULT current_date,
    notes          text,
    created_by     bigint,
    created_at     timestamptz NOT NULL DEFAULT now(),
    modified_by    bigint,
    modified_at    timestamptz,
    UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, member_id) REFERENCES member (tenant_id, id)
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_workout_plan_active ON workout_plan (tenant_id, member_id) WHERE status = 'ACTIVE' AND member_id IS NOT NULL;
CALL apply_tenant_rls('workout_plan');
CALL attach_audit('workout_plan');
GRANT SELECT ON workout_plan TO gms_app;

CREATE TABLE IF NOT EXISTS workout_plan_day (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id   bigint      NOT NULL REFERENCES tenant (id),
    plan_id     bigint      NOT NULL,
    day_no      int         NOT NULL,
    name        text        NOT NULL,
    created_by  bigint,
    created_at  timestamptz NOT NULL DEFAULT now(),
    modified_by bigint,
    modified_at timestamptz,
    UNIQUE (tenant_id, id),
    UNIQUE (plan_id, day_no),
    FOREIGN KEY (tenant_id, plan_id) REFERENCES workout_plan (tenant_id, id)
);

CALL apply_tenant_rls('workout_plan_day');
GRANT SELECT ON workout_plan_day TO gms_app;

CREATE TABLE IF NOT EXISTS workout_plan_exercise (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id    bigint      NOT NULL REFERENCES tenant (id),
    day_id       bigint      NOT NULL,
    sort_order   int         NOT NULL,
    exercise_id  bigint      NOT NULL REFERENCES exercise (id),
    sets         smallint    NOT NULL CHECK (sets BETWEEN 1 AND 20),
    rep_min      smallint    CHECK (rep_min BETWEEN 1 AND 100),
    rep_max      smallint    CHECK (rep_max BETWEEN 1 AND 100),
    duration_sec int         CHECK (duration_sec BETWEEN 5 AND 7200),
    rest_sec     int         CHECK (rest_sec BETWEEN 0 AND 600),
    note         text,
    created_by   bigint,
    created_at   timestamptz NOT NULL DEFAULT now(),
    modified_by  bigint,
    modified_at  timestamptz,
    CHECK (rep_min IS NULL OR rep_max IS NULL OR rep_min <= rep_max),
    FOREIGN KEY (tenant_id, day_id) REFERENCES workout_plan_day (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_workout_plan_exercise_day ON workout_plan_exercise (tenant_id, day_id, sort_order);
CALL apply_tenant_rls('workout_plan_exercise');
GRANT SELECT ON workout_plan_exercise TO gms_app;

INSERT INTO default_role_permission (role_name, module_id, can_view, can_add, can_edit, can_delete, can_export, can_print) VALUES
    ('Manager',    24, true, true,  true,  false, false, true),
    ('Trainer',    24, true, true,  true,  false, false, true),
    ('Front Desk', 24, true, false, false, false, false, true)
ON CONFLICT (role_name, module_id) DO NOTHING;

SELECT apply_default_roles_to_all_gyms();

CREATE OR REPLACE FUNCTION workout_plan_insert_days(p_tenant_id bigint, p_plan_id bigint, p_days jsonb) RETURNS void
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_day    record;
    v_ex     record;
    v_day_id bigint;
BEGIN
    IF jsonb_typeof(p_days) <> 'array' OR jsonb_array_length(p_days) = 0 THEN
        RAISE EXCEPTION 'A plan needs at least one day.' USING ERRCODE = 'P0001';
    END IF;
    IF EXISTS (SELECT 1 FROM jsonb_array_elements(p_days) d, jsonb_array_elements(coalesce(d -> 'exercises', '[]'::jsonb)) x
               WHERE NOT EXISTS (SELECT 1 FROM exercise e WHERE e.id = (x ->> 'exerciseId')::bigint AND e.is_active)) THEN
        RAISE EXCEPTION 'The plan has an exercise that does not exist.' USING ERRCODE = 'P0001';
    END IF;

    FOR v_day IN SELECT value, ordinality FROM jsonb_array_elements(p_days) WITH ORDINALITY LOOP
        INSERT INTO workout_plan_day (tenant_id, plan_id, day_no, name)
        VALUES (p_tenant_id, p_plan_id, v_day.ordinality, left(coalesce(nullif(trim(v_day.value ->> 'name'), ''), 'Day ' || v_day.ordinality), 100))
        RETURNING id INTO v_day_id;

        FOR v_ex IN SELECT value, ordinality FROM jsonb_array_elements(coalesce(v_day.value -> 'exercises', '[]'::jsonb)) WITH ORDINALITY LOOP
            INSERT INTO workout_plan_exercise (tenant_id, day_id, sort_order, exercise_id, sets, rep_min, rep_max, duration_sec, rest_sec, note)
            VALUES (p_tenant_id, v_day_id, v_ex.ordinality, (v_ex.value ->> 'exerciseId')::bigint,
                    coalesce((v_ex.value ->> 'sets')::smallint, 3), (v_ex.value ->> 'repMin')::smallint, (v_ex.value ->> 'repMax')::smallint,
                    (v_ex.value ->> 'durationSec')::int, (v_ex.value ->> 'restSec')::int, left(v_ex.value ->> 'note', 300));
        END LOOP;
    END LOOP;
END
$$;

-- Makes a template (p_member_id empty) or a member's plan; the member's earlier active plan is archived.
CREATE OR REPLACE FUNCTION workout_plan_save(
    p_tenant_id bigint, p_user_id bigint, p_member_id bigint, p_name text, p_goal text, p_level text,
    p_days_per_week int, p_source text, p_notes text, p_days jsonb)
RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    v_id bigint;
BEGIN
    PERFORM set_config('app.tenant_id', p_tenant_id::text, true);
    PERFORM set_config('app.user_id', coalesce(p_user_id, 0)::text, true);

    IF p_member_id IS NOT NULL THEN
        IF NOT EXISTS (SELECT 1 FROM member WHERE tenant_id = p_tenant_id AND id = p_member_id) THEN
            RAISE EXCEPTION 'Member not found.' USING ERRCODE = 'P0001';
        END IF;
        UPDATE workout_plan SET status = 'ARCHIVED', modified_by = p_user_id, modified_at = now()
        WHERE tenant_id = p_tenant_id AND member_id = p_member_id AND status = 'ACTIVE';
    END IF;

    INSERT INTO workout_plan (tenant_id, name, goal, level, days_per_week, member_id, source, started_on, notes, created_by)
    VALUES (p_tenant_id, left(trim(p_name), 100), p_goal, p_level, p_days_per_week, p_member_id, p_source, current_date, left(p_notes, 500), p_user_id)
    RETURNING id INTO v_id;

    PERFORM workout_plan_insert_days(p_tenant_id, v_id, p_days);
    RETURN v_id;
END
$$;

CREATE OR REPLACE FUNCTION workout_plan_replace(p_tenant_id bigint, p_user_id bigint, p_plan_id bigint, p_name text, p_days jsonb) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    PERFORM set_config('app.tenant_id', p_tenant_id::text, true);
    PERFORM set_config('app.user_id', coalesce(p_user_id, 0)::text, true);

    IF NOT EXISTS (SELECT 1 FROM workout_plan WHERE tenant_id = p_tenant_id AND id = p_plan_id AND status = 'ACTIVE') THEN
        RETURN false;
    END IF;

    DELETE FROM workout_plan_exercise WHERE tenant_id = p_tenant_id AND day_id IN (SELECT id FROM workout_plan_day WHERE plan_id = p_plan_id);
    DELETE FROM workout_plan_day WHERE tenant_id = p_tenant_id AND plan_id = p_plan_id;
    PERFORM workout_plan_insert_days(p_tenant_id, p_plan_id, p_days);
    UPDATE workout_plan SET name = left(trim(p_name), 100), days_per_week = jsonb_array_length(p_days), modified_by = p_user_id, modified_at = now()
    WHERE tenant_id = p_tenant_id AND id = p_plan_id;
    RETURN true;
END
$$;

CREATE OR REPLACE FUNCTION workout_plan_archive(p_tenant_id bigint, p_user_id bigint, p_plan_id bigint) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    PERFORM set_config('app.tenant_id', p_tenant_id::text, true);
    PERFORM set_config('app.user_id', coalesce(p_user_id, 0)::text, true);
    UPDATE workout_plan SET status = 'ARCHIVED', modified_by = p_user_id, modified_at = now()
    WHERE tenant_id = p_tenant_id AND id = p_plan_id AND status = 'ACTIVE';
    RETURN FOUND;
END
$$;

CREATE OR REPLACE FUNCTION workout_plan_json(p_tenant_id bigint, p_plan_id bigint) RETURNS jsonb
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT jsonb_build_object(
        'id', p.id, 'name', p.name, 'goal', p.goal, 'level', p.level, 'daysPerWeek', p.days_per_week,
        'isTemplate', p.member_id IS NULL, 'memberId', p.member_id, 'status', p.status, 'source', p.source,
        'startedOn', p.started_on, 'notes', p.notes,
        'days', coalesce((
            SELECT jsonb_agg(jsonb_build_object(
                'id', d.id, 'dayNo', d.day_no, 'name', d.name,
                'exercises', coalesce((
                    SELECT jsonb_agg(jsonb_build_object(
                        'id', x.id, 'exerciseId', e.id, 'name', e.name, 'muscleGroup', e.muscle_group, 'slot', e.slot,
                        'isTimed', e.is_timed, 'cues', e.cues, 'videoUrl', e.video_url,
                        'sets', x.sets, 'repMin', x.rep_min, 'repMax', x.rep_max, 'durationSec', x.duration_sec,
                        'restSec', x.rest_sec, 'note', x.note) ORDER BY x.sort_order)
                    FROM workout_plan_exercise x JOIN exercise e ON e.id = x.exercise_id
                    WHERE x.tenant_id = d.tenant_id AND x.day_id = d.id), '[]'::jsonb)) ORDER BY d.day_no)
            FROM workout_plan_day d WHERE d.tenant_id = p.tenant_id AND d.plan_id = p.id), '[]'::jsonb))
    FROM workout_plan p WHERE p.tenant_id = p_tenant_id AND p.id = p_plan_id
$$;

-- Plans of a gym: templates (p_member_id empty and p_templates true) or one member's plans, newest first.
CREATE OR REPLACE FUNCTION workout_plan_list(p_tenant_id bigint, p_member_id bigint, p_templates boolean)
RETURNS TABLE (id bigint, name text, goal text, level text, days_per_week int, member_id bigint, member_name text, status text, started_on date)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT p.id, p.name, p.goal::text, p.level::text, p.days_per_week, p.member_id, m.name, p.status::text, p.started_on
    FROM workout_plan p LEFT JOIN member m ON m.tenant_id = p.tenant_id AND m.id = p.member_id
    WHERE p.tenant_id = p_tenant_id AND p.status = 'ACTIVE'
      AND ((p_templates AND p.member_id IS NULL) OR (NOT p_templates AND p.member_id = p_member_id))
    ORDER BY p.id DESC
$$;

-- Copies a template (or any plan) to a member as their active plan.
CREATE OR REPLACE FUNCTION workout_plan_assign(p_tenant_id bigint, p_user_id bigint, p_plan_id bigint, p_member_id bigint) RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    p    workout_plan%ROWTYPE;
    v_days jsonb;
BEGIN
    SELECT * INTO p FROM workout_plan WHERE tenant_id = p_tenant_id AND id = p_plan_id;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Plan not found.' USING ERRCODE = 'P0001';
    END IF;

    SELECT jsonb_agg(jsonb_build_object('name', d.name, 'exercises', coalesce((
               SELECT jsonb_agg(jsonb_build_object('exerciseId', x.exercise_id, 'sets', x.sets, 'repMin', x.rep_min, 'repMax', x.rep_max,
                                                   'durationSec', x.duration_sec, 'restSec', x.rest_sec, 'note', x.note) ORDER BY x.sort_order)
               FROM workout_plan_exercise x WHERE x.tenant_id = d.tenant_id AND x.day_id = d.id), '[]'::jsonb)) ORDER BY d.day_no)
    INTO v_days FROM workout_plan_day d WHERE d.tenant_id = p_tenant_id AND d.plan_id = p_plan_id;

    RETURN workout_plan_save(p_tenant_id, p_user_id, p_member_id, p.name, p.goal, p.level, p.days_per_week, 'TRAINER', p.notes, v_days);
END
$$;

CREATE OR REPLACE FUNCTION client_workout_plans()
RETURNS TABLE (plan_id bigint, tenant_id bigint, gym_name text, name text, goal text, days_per_week int, started_on date)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT p.id, p.tenant_id, cp.display_name, p.name, p.goal::text, p.days_per_week, p.started_on
    FROM member m
    JOIN workout_plan p ON p.tenant_id = m.tenant_id AND p.member_id = m.id AND p.status = 'ACTIVE'
    JOIN company_profile cp ON cp.tenant_id = m.tenant_id
    WHERE m.client_id = current_client_id() AND m.is_active
    ORDER BY p.started_on DESC
$$;

CREATE OR REPLACE FUNCTION client_workout_plan(p_plan_id bigint) RETURNS jsonb
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT workout_plan_json(p.tenant_id, p.id)
    FROM workout_plan p JOIN member m ON m.tenant_id = p.tenant_id AND m.id = p.member_id
    WHERE p.id = p_plan_id AND m.client_id = current_client_id()
$$;

REVOKE EXECUTE ON FUNCTION workout_plan_insert_days(bigint, bigint, jsonb) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION workout_plan_save(bigint, bigint, bigint, text, text, text, int, text, text, jsonb) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION workout_plan_replace(bigint, bigint, bigint, text, jsonb) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION workout_plan_archive(bigint, bigint, bigint) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION workout_plan_json(bigint, bigint) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION workout_plan_list(bigint, bigint, boolean) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION workout_plan_assign(bigint, bigint, bigint, bigint) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_workout_plans() FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_workout_plan(bigint) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION workout_plan_save(bigint, bigint, bigint, text, text, text, int, text, text, jsonb) TO gms_app;
GRANT EXECUTE ON FUNCTION workout_plan_replace(bigint, bigint, bigint, text, jsonb) TO gms_app;
GRANT EXECUTE ON FUNCTION workout_plan_archive(bigint, bigint, bigint) TO gms_app;
GRANT EXECUTE ON FUNCTION workout_plan_json(bigint, bigint) TO gms_app;
GRANT EXECUTE ON FUNCTION workout_plan_list(bigint, bigint, boolean) TO gms_app;
GRANT EXECUTE ON FUNCTION workout_plan_assign(bigint, bigint, bigint, bigint) TO gms_app;
GRANT EXECUTE ON FUNCTION client_workout_plans() TO gms_app;
GRANT EXECUTE ON FUNCTION client_workout_plan(bigint) TO gms_app;
