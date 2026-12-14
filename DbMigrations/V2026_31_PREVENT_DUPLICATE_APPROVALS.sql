-- WiKIS 2026.31: Ensure one approvals record per Bauvorhaben or Bedarf.
-- Apply to TEST before deploying the updated API. Never delete historical rows automatically.
BEGIN;

DO $check$
BEGIN
    IF EXISTS (
        SELECT 1 FROM wikis.wtb_ssp_roadwork_approvals
        WHERE uuid_roadwork_activity IS NOT NULL
        GROUP BY uuid_roadwork_activity HAVING COUNT(*) > 1
    ) THEN
        RAISE EXCEPTION 'Duplicate approvals exist for Bauvorhaben. Clean and review them before applying this migration.';
    END IF;

    IF EXISTS (
        SELECT 1 FROM wikis.wtb_ssp_roadwork_approvals
        WHERE uuid_roadwork_need IS NOT NULL
        GROUP BY uuid_roadwork_need HAVING COUNT(*) > 1
    ) THEN
        RAISE EXCEPTION 'Duplicate approvals exist for Bedarfe. Clean and review them before applying this migration.';
    END IF;
END
$check$;

CREATE UNIQUE INDEX IF NOT EXISTS ux_wikis_approvals_one_per_activity
    ON wikis.wtb_ssp_roadwork_approvals (uuid_roadwork_activity)
    WHERE uuid_roadwork_activity IS NOT NULL;

CREATE UNIQUE INDEX IF NOT EXISTS ux_wikis_approvals_one_per_need
    ON wikis.wtb_ssp_roadwork_approvals (uuid_roadwork_need)
    WHERE uuid_roadwork_need IS NOT NULL;

COMMIT;
