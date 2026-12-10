-- Set ExpectedDatabase to the exact target. Run before deploying the new API.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @ExpectedDatabase sysname = N'CHANGE_ME';
IF DB_NAME() <> @ExpectedDatabase THROW 51000, N'Wrong database. Set ExpectedDatabase before running.', 1;
BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM dbo.SalaryCoefficients GROUP BY EmployeeId, EffectiveFrom HAVING COUNT(*) > 1)
BEGIN
 SELECT EmployeeId, EffectiveFrom, COUNT(*) AS DuplicateCount FROM dbo.SalaryCoefficients GROUP BY EmployeeId, EffectiveFrom HAVING COUNT(*) > 1;
 THROW 51001, N'Duplicate salary dates. Review data manually; no rows were changed.', 1;
END;
IF OBJECT_ID(N'dbo.SalaryChangeRequests', N'U') IS NULL
BEGIN
CREATE TABLE dbo.[SalaryChangeRequests] (
    [Id] int NOT NULL IDENTITY,
    [EmployeeId] int NOT NULL,
    [StoreIdAtSubmission] int NOT NULL,
    [Kind] nvarchar(10) NOT NULL,
    [SalaryGradeId] int NOT NULL,
    [GradeCodeSnapshot] nvarchar(100) NOT NULL,
    [ProposedBaseSalaryPerHour] decimal(18,2) NOT NULL,
    [ProposedSalaryType] nvarchar(20) NOT NULL,
    [ProposedCoefficient] decimal(18,4) NOT NULL,
    [EffectiveFrom] date NOT NULL,
    [BaselineFingerprint] nvarchar(64) NOT NULL,
    [BaselineSalaryCoefficientId] int NULL,
    [PreviousEffectiveFrom] date NULL,
    [PreviousBaseSalaryPerHour] decimal(18,2) NULL,
    [PreviousSalaryType] nvarchar(20) NULL,
    [PreviousCoefficient] decimal(18,4) NULL,
    [MinTenureMonthsSnapshot] int NOT NULL,
    [MinWorkedHoursSnapshot] decimal(18,4) NOT NULL,
    [TenureMonthsAtSubmission] int NOT NULL,
    [WorkedHoursAtSubmission] decimal(18,4) NOT NULL,
    [Reason] nvarchar(2000) NOT NULL,
    [RequestedByUserId] int NOT NULL,
    [RequestedAt] datetime2 NOT NULL,
    [ClientRequestId] uniqueidentifier NOT NULL,
    [Status] nvarchar(10) NOT NULL,
    [ReviewedByUserId] int NULL,
    [ReviewedAt] datetime2 NULL,
    [RejectionReason] nvarchar(2000) NULL,
    [AppliedSalaryCoefficientId] int NULL,
    CONSTRAINT [PK_SalaryChangeRequests] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_SalaryChangeRequests_Kind] CHECK ("Kind" IN ('Initial', 'Raise')),
    CONSTRAINT [CK_SalaryChangeRequests_State] CHECK (("Status" = 'Pending' AND "ReviewedByUserId" IS NULL AND "ReviewedAt" IS NULL AND "AppliedSalaryCoefficientId" IS NULL AND "RejectionReason" IS NULL) OR ("Status" = 'Approved' AND "ReviewedByUserId" IS NOT NULL AND "ReviewedAt" IS NOT NULL AND "AppliedSalaryCoefficientId" IS NOT NULL AND "RejectionReason" IS NULL) OR ("Status" = 'Rejected' AND "ReviewedByUserId" IS NOT NULL AND "ReviewedAt" IS NOT NULL AND "AppliedSalaryCoefficientId" IS NULL AND "RejectionReason" IS NOT NULL)),
    CONSTRAINT [FK_SalaryChangeRequests_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES dbo.[Employees] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalaryChangeRequests_SalaryCoefficients_AppliedSalaryCoefficientId] FOREIGN KEY ([AppliedSalaryCoefficientId]) REFERENCES dbo.[SalaryCoefficients] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalaryChangeRequests_SalaryGrades_SalaryGradeId] FOREIGN KEY ([SalaryGradeId]) REFERENCES dbo.[SalaryGrades] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalaryChangeRequests_Stores_StoreIdAtSubmission] FOREIGN KEY ([StoreIdAtSubmission]) REFERENCES dbo.[Stores] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalaryChangeRequests_Users_RequestedByUserId] FOREIGN KEY ([RequestedByUserId]) REFERENCES dbo.[Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalaryChangeRequests_Users_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES dbo.[Users] ([Id]) ON DELETE NO ACTION
);
END;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryChangeRequests_AppliedSalaryCoefficientId' AND object_id=OBJECT_ID(N'dbo.SalaryChangeRequests'))
 CREATE INDEX [IX_SalaryChangeRequests_AppliedSalaryCoefficientId] ON dbo.[SalaryChangeRequests] ([AppliedSalaryCoefficientId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryChangeRequests_EmployeeId' AND object_id=OBJECT_ID(N'dbo.SalaryChangeRequests'))
 CREATE UNIQUE INDEX [IX_SalaryChangeRequests_EmployeeId] ON dbo.[SalaryChangeRequests] ([EmployeeId]) WHERE "Status" = 'Pending';
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryChangeRequests_EmployeeId_RequestedAt' AND object_id=OBJECT_ID(N'dbo.SalaryChangeRequests'))
 CREATE INDEX [IX_SalaryChangeRequests_EmployeeId_RequestedAt] ON dbo.[SalaryChangeRequests] ([EmployeeId], [RequestedAt]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryChangeRequests_RequestedByUserId_ClientRequestId' AND object_id=OBJECT_ID(N'dbo.SalaryChangeRequests'))
 CREATE UNIQUE INDEX [IX_SalaryChangeRequests_RequestedByUserId_ClientRequestId] ON dbo.[SalaryChangeRequests] ([RequestedByUserId], [ClientRequestId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryChangeRequests_ReviewedByUserId' AND object_id=OBJECT_ID(N'dbo.SalaryChangeRequests'))
 CREATE INDEX [IX_SalaryChangeRequests_ReviewedByUserId] ON dbo.[SalaryChangeRequests] ([ReviewedByUserId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryChangeRequests_SalaryGradeId' AND object_id=OBJECT_ID(N'dbo.SalaryChangeRequests'))
 CREATE INDEX [IX_SalaryChangeRequests_SalaryGradeId] ON dbo.[SalaryChangeRequests] ([SalaryGradeId]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryChangeRequests_Status_RequestedAt_Id' AND object_id=OBJECT_ID(N'dbo.SalaryChangeRequests'))
 CREATE INDEX [IX_SalaryChangeRequests_Status_RequestedAt_Id] ON dbo.[SalaryChangeRequests] ([Status], [RequestedAt], [Id]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryChangeRequests_StoreIdAtSubmission' AND object_id=OBJECT_ID(N'dbo.SalaryChangeRequests'))
 CREATE INDEX [IX_SalaryChangeRequests_StoreIdAtSubmission] ON dbo.[SalaryChangeRequests] ([StoreIdAtSubmission]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_SalaryCoefficients_EmployeeId_EffectiveFrom' AND object_id=OBJECT_ID(N'dbo.SalaryCoefficients'))
 CREATE UNIQUE INDEX [IX_SalaryCoefficients_EmployeeId_EffectiveFrom] ON dbo.[SalaryCoefficients] ([EmployeeId], [EffectiveFrom]);
COMMIT;
