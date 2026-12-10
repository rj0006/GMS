-- 013: gym profile logo and the Gym Setup screen.

ALTER TABLE company_profile ADD COLUMN IF NOT EXISTS logo_path text;

INSERT INTO module (id, code, name, sort_order) VALUES (2, 'gym_setup', 'Gym Setup', 20)
ON CONFLICT (id) DO NOTHING;

INSERT INTO menu_item (id, parent_id, title, icon, url, module_id, sort_order) VALUES
    (92, 90, 'Gym Setup', 'bi-building', '/GymSetup', 2, 20)
ON CONFLICT (id) DO NOTHING;
