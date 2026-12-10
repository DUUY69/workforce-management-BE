-- Screenshot-specific repair. Keeps the rows selected by existing code:
-- EffectiveFrom DESC, CreatedAt DESC: June Id 44, July Id 43.
-- All six originals are retained in a separate backup table. No payroll is recalculated.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @ExpectedDatabase sysname = N'CHANGE_ME';
IF DB_NAME() <> @ExpectedDatabase THROW 51000, N'Wrong database. Set ExpectedDatabase.', 1;
IF @@TRANCOUNT <> 0 THROW 51010, N'Finish or roll back the previous transaction before this repair.', 1;

BEGIN TRANSACTION;
BEGIN TRY
    DECLARE @LockedEmployee int;
    SELECT @LockedEmployee = Id FROM dbo.Employees WITH (UPDLOCK, HOLDLOCK) WHERE Id = 46;
    IF @LockedEmployee IS NULL THROW 51011, N'Employee 46 does not exist.', 1;
    DECLARE @Count int;
    SELECT @Count = COUNT(*) FROM dbo.SalaryCoefficients WITH (UPDLOCK, HOLDLOCK)
    WHERE EmployeeId = 46 AND EffectiveFrom IN ('20260601', '20260701');

    IF OBJECT_ID(N'dbo.SalaryChangeRequests', N'U') IS NOT NULL
        EXEC sys.sp_executesql N'IF EXISTS (SELECT 1 FROM dbo.SalaryChangeRequests WHERE EmployeeId = 46) THROW 51012, N''Salary proposals already exist for employee 46. Review their references before repair.'', 1;';

    IF OBJECT_ID(N'dbo.SalaryCoefficients_Repair46_20260607_Backup', N'U') IS NOT NULL
    BEGIN
        IF (SELECT COUNT(*) FROM dbo.SalaryCoefficients_Repair46_20260607_Backup) <> 6
            THROW 51013, N'Unexpected backup contents; no changes made.', 1;
        IF @Count = 2
           AND EXISTS (SELECT 1 FROM dbo.SalaryCoefficients WHERE Id = 44 AND EmployeeId = 46 AND EffectiveFrom = '20260601')
           AND EXISTS (SELECT 1 FROM dbo.SalaryCoefficients WHERE Id = 43 AND EmployeeId = 46 AND EffectiveFrom = '20260701')
           AND NOT EXISTS (
               SELECT Id, EmployeeId, BaseSalaryPerHour, SalaryType, Coefficient, EffectiveFrom, Note, CreatedBy, CreatedAt
               FROM dbo.SalaryCoefficients WHERE Id IN (44,43)
               EXCEPT
               SELECT Id, EmployeeId, BaseSalaryPerHour, SalaryType, Coefficient, EffectiveFrom, Note, CreatedBy, CreatedAt
               FROM dbo.SalaryCoefficients_Repair46_20260607_Backup WHERE Id IN (44,43))
        BEGIN
            COMMIT;
            PRINT N'Repair already applied; no changes made.';
            RETURN;
        END;
        THROW 51014, N'Backup exists but database state differs. Inspect before proceeding.', 1;
    END;

    DECLARE @Expected TABLE (Id int PRIMARY KEY, EffectiveFrom date, Amount decimal(18,2));
    INSERT INTO @Expected VALUES (44,'20260601',22000),(36,'20260601',20000),
        (43,'20260701',22000),(42,'20260701',22000),(38,'20260701',22000),(37,'20260701',22000);
    IF @Count <> 6 OR EXISTS (
        SELECT x.Id FROM @Expected x LEFT JOIN dbo.SalaryCoefficients s ON s.Id = x.Id
        WHERE s.Id IS NULL OR s.EmployeeId <> 46 OR s.EffectiveFrom <> x.EffectiveFrom
           OR s.BaseSalaryPerHour <> x.Amount OR s.SalaryType <> 'Hourly' OR s.Coefficient <> 1 OR s.CreatedBy <> 1)
        THROW 51015, N'Data differs from reviewed screenshot. Repair stopped.', 1;
    IF EXISTS (
        SELECT 1 FROM dbo.SalaryCoefficients s JOIN dbo.SalaryCoefficients keeper
          ON keeper.Id = CASE WHEN s.EffectiveFrom = '20260601' THEN 44 ELSE 43 END
        WHERE s.EmployeeId = 46 AND s.EffectiveFrom IN ('20260601','20260701')
          AND s.Id <> keeper.Id AND s.CreatedAt >= keeper.CreatedAt)
        THROW 51016, N'Kept rows are not the unique newest rows. Repair stopped.', 1;

    SELECT Id + 0 AS Id, EmployeeId, BaseSalaryPerHour, SalaryType, Coefficient, EffectiveFrom, Note, CreatedBy, CreatedAt
    INTO dbo.SalaryCoefficients_Repair46_20260607_Backup
    FROM dbo.SalaryCoefficients WHERE EmployeeId = 46 AND EffectiveFrom IN ('20260601','20260701');
    CREATE UNIQUE INDEX IX_Repair46_SalaryBackup_Id ON dbo.SalaryCoefficients_Repair46_20260607_Backup(Id);

    DELETE FROM dbo.SalaryCoefficients
    WHERE EmployeeId = 46 AND Id IN (36,42,38,37) AND EffectiveFrom IN ('20260601','20260701');
    IF @@ROWCOUNT <> 4 THROW 51017, N'Unexpected deleted row count; transaction rolled back.', 1;
    COMMIT;
    SELECT Id, EmployeeId, EffectiveFrom, BaseSalaryPerHour, SalaryType, Coefficient, CreatedAt
    FROM dbo.SalaryCoefficients WHERE EmployeeId = 46 AND EffectiveFrom IN ('20260601','20260701') ORDER BY EffectiveFrom;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK;
    THROW;
END CATCH;
