IF NOT EXISTS (
    SELECT 1
    FROM sys.tables
    WHERE name = 'EmployeeStorePendingChanges'
)
BEGIN
    CREATE TABLE dbo.EmployeeStorePendingChanges (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        EmployeeId INT NOT NULL,
        OldPrimaryStoreId INT NULL,
        NewPrimaryStoreId INT NOT NULL,
        OldStoreIds NVARCHAR(500) NULL,
        NewStoreIds NVARCHAR(500) NOT NULL,
        ApplyDate DATETIME2 NULL,
        IsApplied BIT NOT NULL CONSTRAINT DF_EmployeeStorePendingChanges_IsApplied DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_EmployeeStorePendingChanges_CreatedAt DEFAULT GETUTCDATE(),
        CreatedBy INT NOT NULL,
        AppliedAt DATETIME2 NULL,
        CONSTRAINT FK_EmployeeStorePendingChanges_Employee FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees(Id) ON DELETE CASCADE,
        CONSTRAINT FK_EmployeeStorePendingChanges_CreatedBy FOREIGN KEY (CreatedBy) REFERENCES dbo.Users(Id)
    );

    CREATE INDEX IX_EmployeeStorePendingChanges_EmployeeId
        ON dbo.EmployeeStorePendingChanges (EmployeeId, IsApplied, ApplyDate);

    CREATE INDEX IX_EmployeeStorePendingChanges_ApplyDate
        ON dbo.EmployeeStorePendingChanges (IsApplied, ApplyDate);
END;
GO

PRINT '34_EmployeeStorePendingChanges applied.';
GO
