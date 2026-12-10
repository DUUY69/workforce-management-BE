BEGIN;
SET LOCAL search_path TO public;
DO $$ DECLARE expected_database text := 'CHANGE_ME'; BEGIN
    IF current_database() <> expected_database THEN RAISE EXCEPTION 'Wrong database'; END IF;
    IF to_regclass('public."AttendanceAdjustmentRequests"') IS NOT NULL THEN
        IF EXISTS (SELECT 1 FROM public."AttendanceAdjustmentRequests") THEN
            RAISE EXCEPTION 'Adjustment history exists: keep schema and deploy a forward fix';
        END IF;
        DROP TABLE public."AttendanceAdjustmentRequests";
    END IF;
END $$;
COMMIT;
