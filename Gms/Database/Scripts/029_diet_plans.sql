-- 029: diet templates and member diet plans, built like the workout plans (a template has no member).
-- The functions are SECURITY DEFINER and take the gym from the caller (always the signed-in user's claim).

INSERT INTO module (id, code, name, sort_order) VALUES (25, 'diet_plans', 'Diet Plans', 120)
ON CONFLICT (id) DO NOTHING;

CREATE TABLE IF NOT EXISTS diet_plan (
    id               bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id        bigint      NOT NULL REFERENCES tenant (id),
    name             text        NOT NULL,
    goal             varchar(15) CHECK (goal IN ('FAT_LOSS', 'MUSCLE_GAIN', 'STRENGTH', 'GENERAL_FITNESS')),
    food_type        varchar(7)  NOT NULL CHECK (food_type IN ('VEG', 'EGG', 'NONVEG')),
    kcal_target      int         NOT NULL CHECK (kcal_target BETWEEN 800 AND 6000),
    protein_target_g int         NOT NULL CHECK (protein_target_g BETWEEN 20 AND 400),
    carbs_target_g   int         CHECK (carbs_target_g >= 0),
    fat_target_g     int         CHECK (fat_target_g >= 0),
    member_id        bigint,
    status           varchar(8)  NOT NULL DEFAULT 'ACTIVE' CHECK (status IN ('ACTIVE', 'ARCHIVED')),
    source           varchar(7)  NOT NULL DEFAULT 'TRAINER' CHECK (source IN ('TRAINER', 'CLIENT')),
    started_on       date        NOT NULL DEFAULT current_date,
    notes            text,
    created_by       bigint,
    created_at       timestamptz NOT NULL DEFAULT now(),
    modified_by      bigint,
    modified_at      timestamptz,
    UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, member_id) REFERENCES member (tenant_id, id)
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_diet_plan_active ON diet_plan (tenant_id, member_id) WHERE status = 'ACTIVE' AND member_id IS NOT NULL;
CALL apply_tenant_rls('diet_plan');
CALL attach_audit('diet_plan');
GRANT SELECT ON diet_plan TO gms_app;

CREATE TABLE IF NOT EXISTS diet_meal (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id   bigint      NOT NULL REFERENCES tenant (id),
    plan_id     bigint      NOT NULL,
    sort_order  int         NOT NULL,
    name        text        NOT NULL,
    created_by  bigint,
    created_at  timestamptz NOT NULL DEFAULT now(),
    modified_by bigint,
    modified_at timestamptz,
    UNIQUE (tenant_id, id),
    UNIQUE (plan_id, sort_order),
    FOREIGN KEY (tenant_id, plan_id) REFERENCES diet_plan (tenant_id, id)
);

CALL apply_tenant_rls('diet_meal');
GRANT SELECT ON diet_meal TO gms_app;

CREATE TABLE IF NOT EXISTS diet_meal_item (
    id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id   bigint      NOT NULL REFERENCES tenant (id),
    meal_id     bigint      NOT NULL,
    sort_order  int         NOT NULL,
    food_id     bigint      NOT NULL REFERENCES food (id),
    servings    numeric(4,1) NOT NULL CHECK (servings BETWEEN 0.5 AND 20),
    note        text,
    created_by  bigint,
    created_at  timestamptz NOT NULL DEFAULT now(),
    modified_by bigint,
    modified_at timestamptz,
    FOREIGN KEY (tenant_id, meal_id) REFERENCES diet_meal (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_diet_meal_item_meal ON diet_meal_item (tenant_id, meal_id, sort_order);
CALL apply_tenant_rls('diet_meal_item');
GRANT SELECT ON diet_meal_item TO gms_app;

INSERT INTO default_role_permission (role_name, module_id, can_view, can_add, can_edit, can_delete, can_export, can_print) VALUES
    ('Manager',    25, true, true,  true,  false, false, true),
    ('Trainer',    25, true, true,  true,  false, false, true),
    ('Front Desk', 25, true, false, false, false, false, true)
ON CONFLICT (role_name, module_id) DO NOTHING;

SELECT apply_default_roles_to_all_gyms();

CREATE OR REPLACE FUNCTION diet_plan_insert_meals(p_tenant_id bigint, p_plan_id bigint, p_meals jsonb) RETURNS void
LANGUAGE plpgsql
SET search_path = public, pg_temp
AS $$
DECLARE
    v_meal    record;
    v_item    record;
    v_meal_id bigint;
BEGIN
    IF jsonb_typeof(p_meals) <> 'array' OR jsonb_array_length(p_meals) = 0 THEN
        RAISE EXCEPTION 'A diet plan needs at least one meal.' USING ERRCODE = 'P0001';
    END IF;
    IF EXISTS (SELECT 1 FROM jsonb_array_elements(p_meals) m, jsonb_array_elements(coalesce(m -> 'items', '[]'::jsonb)) x
               WHERE NOT EXISTS (SELECT 1 FROM food f WHERE f.id = (x ->> 'foodId')::bigint AND f.is_active)) THEN
        RAISE EXCEPTION 'The plan has a food that does not exist.' USING ERRCODE = 'P0001';
    END IF;

    FOR v_meal IN SELECT value, ordinality FROM jsonb_array_elements(p_meals) WITH ORDINALITY LOOP
        INSERT INTO diet_meal (tenant_id, plan_id, sort_order, name)
        VALUES (p_tenant_id, p_plan_id, v_meal.ordinality, left(coalesce(nullif(trim(v_meal.value ->> 'name'), ''), 'Meal ' || v_meal.ordinality), 100))
        RETURNING id INTO v_meal_id;

        FOR v_item IN SELECT value, ordinality FROM jsonb_array_elements(coalesce(v_meal.value -> 'items', '[]'::jsonb)) WITH ORDINALITY LOOP
            INSERT INTO diet_meal_item (tenant_id, meal_id, sort_order, food_id, servings, note)
            VALUES (p_tenant_id, v_meal_id, v_item.ordinality, (v_item.value ->> 'foodId')::bigint,
                    coalesce((v_item.value ->> 'servings')::numeric, 1), left(v_item.value ->> 'note', 300));
        END LOOP;
    END LOOP;
END
$$;

CREATE OR REPLACE FUNCTION diet_plan_save(
    p_tenant_id bigint, p_user_id bigint, p_member_id bigint, p_name text, p_goal text, p_food_type text,
    p_kcal int, p_protein int, p_carbs int, p_fat int, p_source text, p_notes text, p_meals jsonb)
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
        UPDATE diet_plan SET status = 'ARCHIVED', modified_by = p_user_id, modified_at = now()
        WHERE tenant_id = p_tenant_id AND member_id = p_member_id AND status = 'ACTIVE';
    END IF;

    INSERT INTO diet_plan (tenant_id, name, goal, food_type, kcal_target, protein_target_g, carbs_target_g, fat_target_g, member_id, source, started_on, notes, created_by)
    VALUES (p_tenant_id, left(trim(p_name), 100), p_goal, p_food_type, p_kcal, p_protein, p_carbs, p_fat, p_member_id, p_source, current_date, left(p_notes, 500), p_user_id)
    RETURNING id INTO v_id;

    PERFORM diet_plan_insert_meals(p_tenant_id, v_id, p_meals);
    RETURN v_id;
END
$$;

CREATE OR REPLACE FUNCTION diet_plan_replace(p_tenant_id bigint, p_user_id bigint, p_plan_id bigint, p_name text, p_meals jsonb) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    PERFORM set_config('app.tenant_id', p_tenant_id::text, true);
    PERFORM set_config('app.user_id', coalesce(p_user_id, 0)::text, true);

    IF NOT EXISTS (SELECT 1 FROM diet_plan WHERE tenant_id = p_tenant_id AND id = p_plan_id AND status = 'ACTIVE') THEN
        RETURN false;
    END IF;

    DELETE FROM diet_meal_item WHERE tenant_id = p_tenant_id AND meal_id IN (SELECT id FROM diet_meal WHERE plan_id = p_plan_id);
    DELETE FROM diet_meal WHERE tenant_id = p_tenant_id AND plan_id = p_plan_id;
    PERFORM diet_plan_insert_meals(p_tenant_id, p_plan_id, p_meals);
    UPDATE diet_plan SET name = left(trim(p_name), 100), modified_by = p_user_id, modified_at = now()
    WHERE tenant_id = p_tenant_id AND id = p_plan_id;
    RETURN true;
END
$$;

CREATE OR REPLACE FUNCTION diet_plan_archive(p_tenant_id bigint, p_user_id bigint, p_plan_id bigint) RETURNS boolean
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
BEGIN
    PERFORM set_config('app.tenant_id', p_tenant_id::text, true);
    PERFORM set_config('app.user_id', coalesce(p_user_id, 0)::text, true);
    UPDATE diet_plan SET status = 'ARCHIVED', modified_by = p_user_id, modified_at = now()
    WHERE tenant_id = p_tenant_id AND id = p_plan_id AND status = 'ACTIVE';
    RETURN FOUND;
END
$$;

CREATE OR REPLACE FUNCTION diet_plan_json(p_tenant_id bigint, p_plan_id bigint) RETURNS jsonb
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    WITH items AS (
        SELECT mi.meal_id, mi.sort_order,
               jsonb_build_object('id', mi.id, 'foodId', f.id, 'name', f.name, 'serving', f.serving, 'servings', mi.servings,
                                  'kcal', round(mi.servings * f.kcal), 'proteinG', round(mi.servings * f.protein_g, 1),
                                  'carbsG', round(mi.servings * f.carbs_g, 1), 'fatG', round(mi.servings * f.fat_g, 1), 'note', mi.note) AS j,
               mi.servings * f.kcal AS kcal, mi.servings * f.protein_g AS p, mi.servings * f.carbs_g AS c, mi.servings * f.fat_g AS fat
        FROM diet_meal_item mi JOIN food f ON f.id = mi.food_id
        WHERE mi.tenant_id = p_tenant_id),
    meals AS (
        SELECT m.id, m.sort_order, m.name,
               coalesce(jsonb_agg(i.j ORDER BY i.sort_order) FILTER (WHERE i.j IS NOT NULL), '[]'::jsonb) AS items,
               coalesce(sum(i.kcal), 0) AS kcal, coalesce(sum(i.p), 0) AS p, coalesce(sum(i.c), 0) AS c, coalesce(sum(i.fat), 0) AS fat
        FROM diet_meal m LEFT JOIN items i ON i.meal_id = m.id
        WHERE m.tenant_id = p_tenant_id AND m.plan_id = p_plan_id
        GROUP BY m.id, m.sort_order, m.name)
    SELECT jsonb_build_object(
        'id', p.id, 'name', p.name, 'goal', p.goal, 'foodType', p.food_type,
        'kcalTarget', p.kcal_target, 'proteinTargetG', p.protein_target_g, 'carbsTargetG', p.carbs_target_g, 'fatTargetG', p.fat_target_g,
        'isTemplate', p.member_id IS NULL, 'memberId', p.member_id, 'status', p.status, 'source', p.source,
        'startedOn', p.started_on, 'notes', p.notes,
        'totals', jsonb_build_object('kcal', round(coalesce((SELECT sum(kcal) FROM meals), 0)), 'proteinG', round(coalesce((SELECT sum(p) FROM meals), 0), 1),
                                     'carbsG', round(coalesce((SELECT sum(c) FROM meals), 0), 1), 'fatG', round(coalesce((SELECT sum(fat) FROM meals), 0), 1)),
        'meals', coalesce((SELECT jsonb_agg(jsonb_build_object(
                    'id', m.id, 'sortOrder', m.sort_order, 'name', m.name, 'items', m.items,
                    'totals', jsonb_build_object('kcal', round(m.kcal), 'proteinG', round(m.p, 1), 'carbsG', round(m.c, 1), 'fatG', round(m.fat, 1))) ORDER BY m.sort_order)
                  FROM meals m), '[]'::jsonb))
    FROM diet_plan p WHERE p.tenant_id = p_tenant_id AND p.id = p_plan_id
$$;

CREATE OR REPLACE FUNCTION diet_plan_list(p_tenant_id bigint, p_member_id bigint, p_templates boolean)
RETURNS TABLE (id bigint, name text, goal text, food_type text, kcal_target int, protein_target_g int, member_id bigint, member_name text, status text, started_on date)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT p.id, p.name, p.goal::text, p.food_type::text, p.kcal_target, p.protein_target_g, p.member_id, m.name, p.status::text, p.started_on
    FROM diet_plan p LEFT JOIN member m ON m.tenant_id = p.tenant_id AND m.id = p.member_id
    WHERE p.tenant_id = p_tenant_id AND p.status = 'ACTIVE'
      AND ((p_templates AND p.member_id IS NULL) OR (NOT p_templates AND p.member_id = p_member_id))
    ORDER BY p.id DESC
$$;

CREATE OR REPLACE FUNCTION diet_plan_assign(p_tenant_id bigint, p_user_id bigint, p_plan_id bigint, p_member_id bigint) RETURNS bigint
LANGUAGE plpgsql SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
DECLARE
    p       diet_plan%ROWTYPE;
    v_meals jsonb;
BEGIN
    SELECT * INTO p FROM diet_plan WHERE tenant_id = p_tenant_id AND id = p_plan_id;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Plan not found.' USING ERRCODE = 'P0001';
    END IF;

    SELECT jsonb_agg(jsonb_build_object('name', m.name, 'items', coalesce((
               SELECT jsonb_agg(jsonb_build_object('foodId', i.food_id, 'servings', i.servings, 'note', i.note) ORDER BY i.sort_order)
               FROM diet_meal_item i WHERE i.tenant_id = m.tenant_id AND i.meal_id = m.id), '[]'::jsonb)) ORDER BY m.sort_order)
    INTO v_meals FROM diet_meal m WHERE m.tenant_id = p_tenant_id AND m.plan_id = p_plan_id;

    RETURN diet_plan_save(p_tenant_id, p_user_id, p_member_id, p.name, p.goal, p.food_type, p.kcal_target, p.protein_target_g,
                          p.carbs_target_g, p.fat_target_g, 'TRAINER', p.notes, v_meals);
END
$$;

CREATE OR REPLACE FUNCTION client_diet_plans()
RETURNS TABLE (plan_id bigint, tenant_id bigint, gym_name text, name text, goal text, kcal_target int, protein_target_g int, started_on date)
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT p.id, p.tenant_id, cp.display_name, p.name, p.goal::text, p.kcal_target, p.protein_target_g, p.started_on
    FROM member m
    JOIN diet_plan p ON p.tenant_id = m.tenant_id AND p.member_id = m.id AND p.status = 'ACTIVE'
    JOIN company_profile cp ON cp.tenant_id = m.tenant_id
    WHERE m.client_id = current_client_id() AND m.is_active
    ORDER BY p.started_on DESC
$$;

CREATE OR REPLACE FUNCTION client_diet_plan(p_plan_id bigint) RETURNS jsonb
LANGUAGE sql STABLE SECURITY DEFINER
SET search_path = public, pg_temp
AS $$
    SELECT diet_plan_json(p.tenant_id, p.id)
    FROM diet_plan p JOIN member m ON m.tenant_id = p.tenant_id AND m.id = p.member_id
    WHERE p.id = p_plan_id AND m.client_id = current_client_id()
$$;

REVOKE EXECUTE ON FUNCTION diet_plan_insert_meals(bigint, bigint, jsonb) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION diet_plan_save(bigint, bigint, bigint, text, text, text, int, int, int, int, text, text, jsonb) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION diet_plan_replace(bigint, bigint, bigint, text, jsonb) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION diet_plan_archive(bigint, bigint, bigint) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION diet_plan_json(bigint, bigint) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION diet_plan_list(bigint, bigint, boolean) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION diet_plan_assign(bigint, bigint, bigint, bigint) FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_diet_plans() FROM PUBLIC;
REVOKE EXECUTE ON FUNCTION client_diet_plan(bigint) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION diet_plan_save(bigint, bigint, bigint, text, text, text, int, int, int, int, text, text, jsonb) TO gms_app;
GRANT EXECUTE ON FUNCTION diet_plan_replace(bigint, bigint, bigint, text, jsonb) TO gms_app;
GRANT EXECUTE ON FUNCTION diet_plan_archive(bigint, bigint, bigint) TO gms_app;
GRANT EXECUTE ON FUNCTION diet_plan_json(bigint, bigint) TO gms_app;
GRANT EXECUTE ON FUNCTION diet_plan_list(bigint, bigint, boolean) TO gms_app;
GRANT EXECUTE ON FUNCTION diet_plan_assign(bigint, bigint, bigint, bigint) TO gms_app;
GRANT EXECUTE ON FUNCTION client_diet_plans() TO gms_app;
GRANT EXECUTE ON FUNCTION client_diet_plan(bigint) TO gms_app;
