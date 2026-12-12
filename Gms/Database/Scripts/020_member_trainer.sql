-- 020: trainer and goal on the member.

ALTER TABLE member ADD COLUMN IF NOT EXISTS trainer_id bigint;
ALTER TABLE member ADD COLUMN IF NOT EXISTS goal varchar(14)
    CHECK (goal IN ('FAT_LOSS', 'MUSCLE_GAIN', 'STRENGTH', 'GENERAL_FITNESS'));

ALTER TABLE member ADD CONSTRAINT member_trainer_fk
    FOREIGN KEY (tenant_id, trainer_id) REFERENCES staff (tenant_id, id);

CREATE INDEX IF NOT EXISTS ix_member_trainer ON member (tenant_id, trainer_id) WHERE trainer_id IS NOT NULL;
