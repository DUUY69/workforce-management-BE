-- SQL Server rollback cho 39_Create_StoreManagers_Table.sql
-- Dong bo lai Stores.ManagerEmployeeId neu dang NULL tu StoreManagers som nhat, sau do xoa dbo.StoreManagers.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.StoreManagers', N'U') IS NOT NULL
    BEGIN
        ;WITH PrimaryMgr AS (
            SELECT StoreId, EmployeeId,
                   ROW_NUMBER() OVER (PARTITION BY StoreId ORDER BY AssignedAt ASC, EmployeeId ASC) AS rn
            FROM dbo.StoreManagers
        )
        UPDATE s
        SET s.ManagerEmployeeId = pm.EmployeeId
        FROM dbo.Stores s
        INNER JOIN PrimaryMgr pm ON pm.StoreId = s.Id AND pm.rn = 1
        WHERE s.ManagerEmployeeId IS NULL;

        DROP TABLE dbo.StoreManagers;
    END

    COMMIT TRANSACTION;
    PRINT '39 rolled back: da xoa dbo.StoreManagers.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
