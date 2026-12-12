-- 018: equipment catalogue (shared by all gyms) and each gym's own equipment list.

CREATE TABLE IF NOT EXISTS equipment_type (
    id        bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    code      text    NOT NULL UNIQUE,
    name      text    NOT NULL,
    category  text    NOT NULL,
    is_active boolean NOT NULL DEFAULT true
);

GRANT SELECT ON equipment_type TO gms_app;

INSERT INTO equipment_type (code, name, category) VALUES
    ('TREADMILL', 'Treadmill', 'Cardio'),
    ('ELLIPTICAL', 'Elliptical', 'Cardio'),
    ('STATIONARY_BIKE', 'Stationary Bike', 'Cardio'),
    ('SPIN_BIKE', 'Spin Bike', 'Cardio'),
    ('ROWING_MACHINE', 'Rowing Machine', 'Cardio'),
    ('AIR_BIKE', 'Air Bike', 'Cardio'),
    ('STAIR_CLIMBER', 'Stair Climber', 'Cardio'),
    ('SKI_ERG', 'Ski Erg', 'Cardio'),
    ('CHEST_PRESS_MACHINE', 'Chest Press Machine', 'Strength Machine'),
    ('PEC_DECK', 'Pec Deck', 'Strength Machine'),
    ('SHOULDER_PRESS_MACHINE', 'Shoulder Press Machine', 'Strength Machine'),
    ('LAT_PULLDOWN', 'Lat Pulldown', 'Strength Machine'),
    ('SEATED_ROW_MACHINE', 'Seated Row Machine', 'Strength Machine'),
    ('LEG_PRESS', 'Leg Press', 'Strength Machine'),
    ('LEG_EXTENSION', 'Leg Extension', 'Strength Machine'),
    ('LEG_CURL', 'Leg Curl', 'Strength Machine'),
    ('HACK_SQUAT', 'Hack Squat', 'Strength Machine'),
    ('SMITH_MACHINE', 'Smith Machine', 'Strength Machine'),
    ('CABLE_CROSSOVER', 'Cable Crossover', 'Strength Machine'),
    ('FUNCTIONAL_TRAINER', 'Functional Trainer', 'Strength Machine'),
    ('HIP_ABDUCTOR', 'Hip Abductor', 'Strength Machine'),
    ('CALF_RAISE_MACHINE', 'Calf Raise Machine', 'Strength Machine'),
    ('ASSISTED_PULL_UP_MACHINE', 'Assisted Pull-up Machine', 'Strength Machine'),
    ('BICEP_CURL_MACHINE', 'Bicep Curl Machine', 'Strength Machine'),
    ('TRICEP_EXTENSION_MACHINE', 'Tricep Extension Machine', 'Strength Machine'),
    ('BACK_EXTENSION', 'Back Extension', 'Strength Machine'),
    ('AB_CRUNCH_MACHINE', 'Ab Crunch Machine', 'Strength Machine'),
    ('BARBELL', 'Barbell', 'Free Weights'),
    ('EZ_BAR', 'EZ Bar', 'Free Weights'),
    ('DUMBBELLS', 'Dumbbells', 'Free Weights'),
    ('KETTLEBELLS', 'Kettlebells', 'Free Weights'),
    ('WEIGHT_PLATES', 'Weight Plates', 'Free Weights'),
    ('TRAP_BAR', 'Trap Bar', 'Free Weights'),
    ('FLAT_BENCH', 'Flat Bench', 'Benches and Racks'),
    ('INCLINE_BENCH', 'Incline Bench', 'Benches and Racks'),
    ('DECLINE_BENCH', 'Decline Bench', 'Benches and Racks'),
    ('ADJUSTABLE_BENCH', 'Adjustable Bench', 'Benches and Racks'),
    ('SQUAT_RACK', 'Squat Rack', 'Benches and Racks'),
    ('POWER_RACK', 'Power Rack', 'Benches and Racks'),
    ('PREACHER_CURL_BENCH', 'Preacher Curl Bench', 'Benches and Racks'),
    ('PULL_UP_BAR', 'Pull-up Bar', 'Benches and Racks'),
    ('DIP_STATION', 'Dip Station', 'Benches and Racks'),
    ('ROMAN_CHAIR', 'Roman Chair', 'Benches and Racks'),
    ('BATTLE_ROPES', 'Battle Ropes', 'Functional'),
    ('MEDICINE_BALL', 'Medicine Ball', 'Functional'),
    ('SWISS_BALL', 'Swiss Ball', 'Functional'),
    ('RESISTANCE_BANDS', 'Resistance Bands', 'Functional'),
    ('TRX_SUSPENSION_TRAINER', 'TRX Suspension Trainer', 'Functional'),
    ('PLYO_BOX', 'Plyo Box', 'Functional'),
    ('AB_ROLLER', 'Ab Roller', 'Functional'),
    ('SLED', 'Sled', 'Functional'),
    ('BOSU_BALL', 'Bosu Ball', 'Functional'),
    ('YOGA_MAT', 'Yoga Mat', 'Functional'),
    ('FOAM_ROLLER', 'Foam Roller', 'Functional'),
    ('JUMP_ROPE', 'Jump Rope', 'Functional'),
    ('SANDBAG', 'Sandbag', 'Functional'),
    ('PUNCHING_BAG', 'Punching Bag', 'Functional')
ON CONFLICT (code) DO NOTHING;

INSERT INTO module (id, code, name, sort_order) VALUES (22, 'equipment', 'Equipment', 100)
ON CONFLICT (id) DO NOTHING;

CREATE TABLE IF NOT EXISTS gym_equipment (
    id                bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id         bigint      NOT NULL REFERENCES tenant (id),
    equipment_type_id bigint      NOT NULL REFERENCES equipment_type (id),
    quantity          int         NOT NULL CHECK (quantity >= 1),
    under_repair      int         NOT NULL DEFAULT 0,
    notes             text,
    is_active         boolean     NOT NULL DEFAULT true,
    created_by        bigint,
    created_at        timestamptz NOT NULL DEFAULT now(),
    modified_by       bigint,
    modified_at       timestamptz,
    CHECK (under_repair >= 0 AND under_repair <= quantity),
    UNIQUE (tenant_id, id),
    UNIQUE (tenant_id, equipment_type_id)
);

CALL apply_tenant_rls('gym_equipment');
CALL attach_audit('gym_equipment');
GRANT SELECT, INSERT, UPDATE ON gym_equipment TO gms_app;

INSERT INTO menu_item (id, parent_id, title, icon, url, module_id, sort_order) VALUES
    (6, NULL, 'Equipment', 'bi-bicycle', '/Equipment', 22, 60)
ON CONFLICT (id) DO NOTHING;

INSERT INTO default_role_permission (role_name, module_id, can_view, can_add, can_edit, can_delete, can_export, can_print) VALUES
    ('Manager',    22, true, true,  true,  false, false, false),
    ('Front Desk', 22, true, false, false, false, false, false),
    ('Trainer',    22, true, false, false, false, false, false)
ON CONFLICT (role_name, module_id) DO NOTHING;

SELECT apply_default_roles_to_all_gyms();
