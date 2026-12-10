-- Set ExpectedDatabase to the exact target. Run before deploying the new API.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @ExpectedDatabase sysname = N'CHANGE_ME';
IF DB_NAME() <> @ExpectedDatabase THROW 51000, N'Wrong database. Set ExpectedDatabase before running.', 1;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.AttendanceAdjustmentRequests', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.[AttendanceAdjustmentRequests] (
        [Id] int NOT NULL IDENTITY,
        [RequestType] nvarchar(20) NOT NULL,
        [EmployeeId] int NOT NULL,
        [StoreId] int NOT NULL,
        [WorkDate] date NOT NULL,
        [ShiftRegistrationId] int NULL,
        [AttendanceId] int NULL,
        [AppliedAttendanceId] int NULL,
        [ScheduledStart] time NULL,
        [ScheduledEnd] time NULL,
        [ActualCheckIn] time NULL,
        [ActualCheckOut] time NULL,
        [OriginalCheckIn] time NULL,
        [OriginalCheckOut] time NULL,
        [OriginalReviewStatus] nvarchar(20) NULL,
        [ProposedCheckIn] time NOT NULL,
        [ProposedCheckOut] time NOT NULL,
        [ApprovedCheckIn] time NULL,
        [ApprovedCheckOut] time NULL,
        [Reason] nvarchar(2000) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [RequestedByUserId] int NOT NULL,
        [RequestedAt] datetime2 NOT NULL,
        [ReviewedByUserId] int NULL,
        [ReviewedAt] datetime2 NULL,
        [ReviewNote] nvarchar(2000) NULL,
        CONSTRAINT [PK_AttendanceAdjustmentRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AttendanceAdjustmentRequests_Type] CHECK ("RequestType" IN ('ManualRecord', 'EditTime')),
        CONSTRAINT [CK_AttendanceAdjustmentRequests_Status] CHECK ("Status" IN ('Pending', 'Approved', 'Rejected')),
        CONSTRAINT [FK_AttendanceAdjustmentRequests_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES dbo.[Employees] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AttendanceAdjustmentRequests_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES dbo.[Stores] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AttendanceAdjustmentRequests_Users_RequestedByUserId] FOREIGN KEY ([RequestedByUserId]) REFERENCES dbo.[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AttendanceAdjustmentRequests_Users_ReviewedByUserId] FOREIGN KEY ([ReviewedByUserId]) REFERENCES dbo.[Users] ([Id]) ON DELETE NO ACTION
    );
END;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_AttendanceAdjustmentRequests_Status_RequestedAt_Id' AND object_id=OBJECT_ID(N'dbo.AttendanceAdjustmentRequests'))
    CREATE INDEX [IX_AttendanceAdjustmentRequests_Status_RequestedAt_Id] ON dbo.[AttendanceAdjustmentRequests] ([Status], [RequestedAt], [Id]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_AttendanceAdjustmentRequests_StoreId_WorkDate_Status' AND object_id=OBJECT_ID(N'dbo.AttendanceAdjustmentRequests'))
    CREATE INDEX [IX_AttendanceAdjustmentRequests_StoreId_WorkDate_Status] ON dbo.[AttendanceAdjustmentRequests] ([StoreId], [WorkDate], [Status]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_AttendanceAdjustmentRequests_EmployeeId_WorkDate' AND object_id=OBJECT_ID(N'dbo.AttendanceAdjustmentRequests'))
    CREATE INDEX [IX_AttendanceAdjustmentRequests_EmployeeId_WorkDate] ON dbo.[AttendanceAdjustmentRequests] ([EmployeeId], [WorkDate]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name=N'IX_AttendanceAdjustmentRequests_AttendanceId' AND object_id=OBJECT_ID(N'dbo.AttendanceAdjustmentRequests'))
    CREATE INDEX [IX_AttendanceAdjustmentRequests_AttendanceId] ON dbo.[AttendanceAdjustmentRequests] ([AttendanceId]);
COMMIT;
