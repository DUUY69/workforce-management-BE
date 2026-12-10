-- SQL Server: Tao bang StoreManagers (nhieu quan ly - nhieu cua hang) va backfill tu Stores.ManagerEmployeeId.
-- An toan chay lai nhieu lan (idempotent).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.StoreManagers', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.StoreManagers (
            StoreId INT NOT NULL,
            EmployeeId INT NOT NULL,
            AssignedAt DATETIME2 NOT NULL CONSTRAINT DF_StoreManagers_AssignedAt DEFAULT SYSUTCDATETIME(),
            CONSTRAINT PK_StoreManagers PRIMARY KEY (StoreId, EmployeeId),
            CONSTRAINT FK_StoreManagers_Stores FOREIGN KEY (StoreId) REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
            CONSTRAINT FK_StoreManagers_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees(Id) ON DELETE CASCADE
        );
        CREATE INDEX IX_StoreManagers_EmployeeId ON dbo.StoreManagers (EmployeeId);
    END
    ELSE IF NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.StoreManagers', N'U') AND name = N'IX_StoreManagers_EmployeeId'
    )
    BEGIN
        CREATE INDEX IX_StoreManagers_EmployeeId ON dbo.StoreManagers (EmployeeId);
    END

    IF COL_LENGTH('dbo.Stores', 'ManagerEmployeeId') IS NOT NULL
    BEGIN
        INSERT INTO dbo.StoreManagers (StoreId, EmployeeId, AssignedAt)
        SELECT s.Id, s.ManagerEmployeeId, SYSUTCDATETIME()
        FROM dbo.Stores s
        INNER JOIN dbo.Employees e ON e.Id = s.ManagerEmployeeId
        WHERE s.ManagerEmployeeId IS NOT NULL
          AND NOT EXISTS (
              SELECT 1 FROM dbo.StoreManagers sm
              WHERE sm.StoreId = s.Id AND sm.EmployeeId = s.ManagerEmployeeId
          );
    END

    COMMIT TRANSACTION;
    PRINT '39 applied: da tao StoreManagers va dong bo tu Stores.ManagerEmployeeId.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
