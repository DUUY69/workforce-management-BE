-- PostgreSQL: Tao bang StoreManagers (nhieu quan ly - nhieu cua hang), bo unique index cu neu co, va backfill.
BEGIN;

CREATE TABLE IF NOT EXISTS "StoreManagers" (
    "StoreId" INT NOT NULL REFERENCES "Stores"("Id") ON DELETE CASCADE,
    "EmployeeId" INT NOT NULL REFERENCES "Employees"("Id") ON DELETE CASCADE,
    "AssignedAt" TIMESTAMPTZ NOT NULL DEFAULT (NOW() AT TIME ZONE 'utc'),
    PRIMARY KEY ("StoreId", "EmployeeId")
);

CREATE INDEX IF NOT EXISTS "IX_StoreManagers_EmployeeId" ON "StoreManagers" ("EmployeeId");

DO $$
DECLARE
    rec RECORD;
BEGIN
    FOR rec IN
        SELECT c.conname AS name, TRUE AS is_constraint
        FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        JOIN pg_namespace n ON n.oid = t.relnamespace
        JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY(c.conkey)
        WHERE n.nspname = current_schema()
          AND t.relname = 'Stores'
          AND c.contype = 'u'
          AND array_length(c.conkey, 1) = 1
          AND a.attname = 'ManagerEmployeeId'
        UNION ALL
        SELECT ic.relname AS name, FALSE AS is_constraint
        FROM pg_index ix
        JOIN pg_class t ON t.oid = ix.indrelid
        JOIN pg_namespace n ON n.oid = t.relnamespace
        JOIN pg_class ic ON ic.oid = ix.indexrelid
        JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ix.indkey[0]
        WHERE n.nspname = current_schema()
          AND t.relname = 'Stores'
          AND ix.indisunique
          AND NOT ix.indisprimary
          AND ix.indnatts = 1
          AND a.attname = 'ManagerEmployeeId'
          AND NOT EXISTS (SELECT 1 FROM pg_constraint c WHERE c.conindid = ix.indexrelid)
    LOOP
        IF rec.is_constraint THEN
            EXECUTE format('ALTER TABLE %I.%I DROP CONSTRAINT IF EXISTS %I', current_schema(), 'Stores', rec.name);
        ELSE
            EXECUTE format('DROP INDEX IF EXISTS %I.%I', current_schema(), rec.name);
        END IF;
    END LOOP;

    IF EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = current_schema()
          AND table_name = 'Stores'
          AND column_name = 'ManagerEmployeeId'
    ) THEN
        INSERT INTO "StoreManagers" ("StoreId", "EmployeeId", "AssignedAt")
        SELECT s."Id", s."ManagerEmployeeId", (NOW() AT TIME ZONE 'utc')
        FROM "Stores" s
        INNER JOIN "Employees" e ON e."Id" = s."ManagerEmployeeId"
        WHERE s."ManagerEmployeeId" IS NOT NULL
        ON CONFLICT ("StoreId", "EmployeeId") DO NOTHING;
    END IF;
END $$;

COMMIT;
