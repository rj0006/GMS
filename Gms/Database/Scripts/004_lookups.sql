-- 004: permission modules. Ids are fixed because C# refers to them (Infrastructure/Auth/AppClaims.cs).

CREATE TABLE IF NOT EXISTS module (
    id         int     PRIMARY KEY,
    code       citext  NOT NULL UNIQUE,
    name       text    NOT NULL,
    parent_id  int     REFERENCES module (id),
    sort_order int     NOT NULL DEFAULT 0,
    is_active  boolean NOT NULL DEFAULT true
);

INSERT INTO module (id, code, name, sort_order) VALUES
    (1,  'dashboard',  'Dashboard',           10),
    (3,  'users',      'Users',               30),
    (4,  'roles',      'Roles & Permissions', 40),
    (10, 'members',    'Members',             50),
    (11, 'plans',      'Plans',               60),
    (12, 'payments',   'Payments',            70),
    (13, 'attendance', 'Attendance',          80)
ON CONFLICT (id) DO NOTHING;

GRANT SELECT ON module TO gms_app;
