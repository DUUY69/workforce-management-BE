-- Restore the four removed records using their original IDs. Leaves backup intact.
-- If migration 39 already created the salary unique index, this rollback removes it
-- because restoring the original duplicate dates is incompatible with that index.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @ExpectedDatabase sysname = N'CHANGE_ME';
IF DB_NAME() <> @ExpectedDatabase THROW 51000, N'Wrong database. Set ExpectedDatabase.', 1;
IF @@TRANCOUNT <> 0 THROW 51010, N'Finish or roll back the previous transaction first.', 1;
IF OBJECT_ID(N'dbo.SalaryCoefficients_Repair46_20260607_Backup',N'U') IS NULL
    THROW 51020, N'Backup not found.', 1;
BEGIN TRANSACTION;
BEGIN TRY
    DECLARE @LockedEmployee int;
    SELECT @LockedEmployee = Id FROM dbo.Employees WITH (UPDLOCK,HOLDLOCK) WHERE Id = 46;
    DECLARE @Count int;
    SELECT @Count = COUNT(*) FROM dbo.SalaryCoefficients WITH (UPDLOCK,HOLDLOCK)
    WHERE EmployeeId = 46 AND EffectiveFrom IN ('20260601','20260701');
    IF OBJECT_ID(N'dbo.SalaryChangeRequests',N'U') IS NOT NULL
        EXEC sys.sp_executesql N'IF EXISTS (SELECT 1 FROM dbo.SalaryChangeRequests) THROW 51021, N''Approval workflow is in use. Do not restore duplicate salary dates.'', 1;';
    IF (SELECT COUNT(*) FROM dbo.SalaryCoefficients_Repair46_20260607_Backup) <> 6
        THROW 51022, N'Unexpected backup contents.', 1;
    -- Both directions ensure no records or fields have changed since backup.
    IF EXISTS (
        SELECT Id,EmployeeId,BaseSalaryPerHour,SalaryType,Coefficient,EffectiveFrom,Note,CreatedBy,CreatedAt
        FROM dbo.SalaryCoefficients WHERE EmployeeId=46 AND EffectiveFrom IN ('20260601','20260701')
        EXCEPT SELECT Id,EmployeeId,BaseSalaryPerHour,SalaryType,Coefficient,EffectiveFrom,Note,CreatedBy,CreatedAt
        FROM dbo.SalaryCoefficients_Repair46_20260607_Backup)
        THROW 51023, N'Salary rows have changed since repair. Rollback stopped.', 1;
    IF @Count = 6
    BEGIN
        COMMIT;
        PRINT N'Original rows already restored.';
        RETURN;
    END;
    IF @Count <> 2 OR EXISTS (SELECT 1 FROM dbo.SalaryCoefficients WHERE Id IN (36,42,38,37))
        THROW 51024, N'Unexpected current salary rows. Rollback stopped.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.SalaryCoefficients WHERE Id=44 AND EmployeeId=46 AND EffectiveFrom='20260601')
       OR NOT EXISTS (SELECT 1 FROM dbo.SalaryCoefficients WHERE Id=43 AND EmployeeId=46 AND EffectiveFrom='20260701')
        THROW 51025, N'Expected kept rows missing.', 1;
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryCoefficients_EmployeeId_EffectiveFrom' AND object_id=OBJECT_ID(N'dbo.SalaryCoefficients'))
        DROP INDEX IX_SalaryCoefficients_EmployeeId_EffectiveFrom ON dbo.SalaryCoefficients;
    SET IDENTITY_INSERT dbo.SalaryCoefficients ON;
    INSERT INTO dbo.SalaryCoefficients (Id,EmployeeId,BaseSalaryPerHour,SalaryType,Coefficient,EffectiveFrom,Note,CreatedBy,CreatedAt)
    SELECT Id,EmployeeId,BaseSalaryPerHour,SalaryType,Coefficient,EffectiveFrom,Note,CreatedBy,CreatedAt
    FROM dbo.SalaryCoefficients_Repair46_20260607_Backup WHERE Id IN (36,42,38,37);
    SET IDENTITY_INSERT dbo.SalaryCoefficients OFF;
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK;
    SET IDENTITY_INSERT dbo.SalaryCoefficients OFF;
    THROW;
END CATCH;
