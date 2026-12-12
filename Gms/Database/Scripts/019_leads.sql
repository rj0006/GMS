-- 019: sales leads with follow-ups; a lead is converted to a member in one step.

INSERT INTO module (id, code, name, sort_order) VALUES (23, 'leads', 'Leads', 55)
ON CONFLICT (id) DO NOTHING;

CREATE TABLE IF NOT EXISTS lead (
    id                  bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id           bigint      NOT NULL REFERENCES tenant (id),
    name                text        NOT NULL,
    mobile              varchar(15) NOT NULL,
    email               citext,
    source              varchar(10) NOT NULL DEFAULT 'WALK_IN'
                        CHECK (source IN ('WALK_IN', 'PHONE', 'REFERRAL', 'SOCIAL', 'WEBSITE', 'OTHER')),
    status              varchar(9)  NOT NULL DEFAULT 'NEW'
                        CHECK (status IN ('NEW', 'CONTACTED', 'TRIAL', 'WON', 'LOST')),
    notes               text,
    follow_up_on        date,
    trial_on            date,
    assigned_to         bigint,
    converted_member_id bigint,
    converted_at        timestamptz,
    created_by          bigint,
    created_at          timestamptz NOT NULL DEFAULT now(),
    modified_by         bigint,
    modified_at         timestamptz,
    UNIQUE (tenant_id, id),
    FOREIGN KEY (tenant_id, assigned_to) REFERENCES staff (tenant_id, id),
    FOREIGN KEY (tenant_id, converted_member_id) REFERENCES member (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_lead_follow_up ON lead (tenant_id, follow_up_on) WHERE status IN ('NEW', 'CONTACTED', 'TRIAL');
CREATE INDEX IF NOT EXISTS ix_lead_mobile ON lead (tenant_id, mobile);
CALL apply_tenant_rls('lead');
CALL attach_audit('lead');
GRANT SELECT, INSERT, UPDATE ON lead TO gms_app;

CREATE TABLE IF NOT EXISTS lead_activity (
    id           bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    tenant_id    bigint      NOT NULL REFERENCES tenant (id),
    lead_id      bigint      NOT NULL,
    status       varchar(9)  NOT NULL,
    note         text        NOT NULL,
    follow_up_on date,
    created_by   bigint,
    created_at   timestamptz NOT NULL DEFAULT now(),
    modified_by  bigint,
    modified_at  timestamptz,
    FOREIGN KEY (tenant_id, lead_id) REFERENCES lead (tenant_id, id)
);

CREATE INDEX IF NOT EXISTS ix_lead_activity_lead ON lead_activity (tenant_id, lead_id, id DESC);
CALL apply_tenant_rls('lead_activity');
CALL attach_audit('lead_activity');
GRANT SELECT, INSERT ON lead_activity TO gms_app;

INSERT INTO menu_item (id, parent_id, title, icon, url, module_id, sort_order) VALUES
    (7, NULL, 'Leads', 'bi-telephone-inbound', '/Leads', 23, 25)
ON CONFLICT (id) DO NOTHING;

INSERT INTO default_role_permission (role_name, module_id, can_view, can_add, can_edit, can_delete, can_export, can_print) VALUES
    ('Manager',    23, true, true, true, false, true,  false),
    ('Sales',      23, true, true, true, false, false, false),
    ('Front Desk', 23, true, true, true, false, false, false)
ON CONFLICT (role_name, module_id) DO NOTHING;

SELECT apply_default_roles_to_all_gyms();
