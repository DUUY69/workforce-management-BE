-- Chuyển hồ sơ ứng tuyển tới cửa hàng / quản lý cửa hàng
IF COL_LENGTH('dbo.JobApplications', 'AssignedStoreId') IS NULL
BEGIN
    ALTER TABLE dbo.JobApplications ADD AssignedStoreId INT NULL;
END
GO

IF COL_LENGTH('dbo.JobApplications', 'AssignedAt') IS NULL
BEGIN
    ALTER TABLE dbo.JobApplications ADD AssignedAt DATETIME2 NULL;
END
GO

IF COL_LENGTH('dbo.JobApplications', 'AssignedBy') IS NULL
BEGIN
    ALTER TABLE dbo.JobApplications ADD AssignedBy INT NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_JobApplications_AssignedStore'
)
BEGIN
    ALTER TABLE dbo.JobApplications
    ADD CONSTRAINT FK_JobApplications_AssignedStore
        FOREIGN KEY (AssignedStoreId) REFERENCES dbo.Stores(Id)
        ON DELETE SET NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes WHERE name = N'IX_JobApplications_AssignedStoreId' AND object_id = OBJECT_ID(N'dbo.JobApplications')
)
BEGIN
    CREATE INDEX IX_JobApplications_AssignedStoreId ON dbo.JobApplications(AssignedStoreId);
END
GO
