-- 021: last visit of a member (dashboard "not seen" list).

CREATE INDEX IF NOT EXISTS ix_attendance_member ON attendance (tenant_id, member_id, check_in DESC);
