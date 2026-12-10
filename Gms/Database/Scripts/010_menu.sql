-- 010: side menu (global, same for every gym; filtered per user by View permission). Maximum depth 4 levels.

CREATE TABLE IF NOT EXISTS menu_item (
    id         int     PRIMARY KEY,
    parent_id  int     REFERENCES menu_item (id),
    title      text    NOT NULL,
    icon       text,
    url        text,
    module_id  int     REFERENCES module (id),
    sort_order int     NOT NULL DEFAULT 0,
    is_active  boolean NOT NULL DEFAULT true,
    CHECK ((url IS NULL) = (module_id IS NULL))
);

CREATE OR REPLACE FUNCTION menu_item_check_depth() RETURNS trigger
LANGUAGE plpgsql
AS $$
DECLARE
    v_depth  int := 1;
    v_parent int := NEW.parent_id;
BEGIN
    WHILE v_parent IS NOT NULL LOOP
        IF v_parent = NEW.id THEN
            RAISE EXCEPTION 'Menu item % would be its own ancestor.', NEW.id USING ERRCODE = 'P0001';
        END IF;
        v_depth := v_depth + 1;
        IF v_depth > 4 THEN
            RAISE EXCEPTION 'Menu items can be nested at most 4 levels deep (item %).', NEW.id USING ERRCODE = 'P0001';
        END IF;
        SELECT parent_id INTO v_parent FROM menu_item WHERE id = v_parent;
    END LOOP;
    RETURN NEW;
END
$$;

DROP TRIGGER IF EXISTS trg_menu_item_depth ON menu_item;
CREATE TRIGGER trg_menu_item_depth BEFORE INSERT OR UPDATE ON menu_item
    FOR EACH ROW EXECUTE FUNCTION menu_item_check_depth();

INSERT INTO menu_item (id, parent_id, title, icon, url, module_id, sort_order) VALUES
    (1,  NULL, 'Dashboard',           'bi-grid-1x2',    '/Dashboard',  1,    10),
    (2,  NULL, 'Members',             'bi-people',      '/Members',    10,   20),
    (3,  NULL, 'Attendance',          'bi-calendar-check', '/Attendance', 13, 30),
    (4,  NULL, 'Payments',            'bi-cash-coin',   '/Payments',   12,   40),
    (90, NULL, 'Settings',            'bi-gear',        NULL,          NULL, 90),
    (91, 90,   'Plans',               'bi-tags',        '/Plans',      11,   10),
    (93, 90,   'Users',               'bi-person-gear', '/Users',      3,    30),
    (94, 90,   'Roles & Permissions', 'bi-shield-lock', '/Roles',      4,    40)
ON CONFLICT (id) DO NOTHING;

GRANT SELECT ON menu_item TO gms_app;
