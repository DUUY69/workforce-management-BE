SET XACT_ABORT ON;
DECLARE @ExpectedDatabase sysname = N'CHANGE_ME';
IF DB_NAME() <> @ExpectedDatabase THROW 51000, N'Wrong database.', 1;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.AttendanceAdjustmentRequests', N'U') IS NOT NULL
BEGIN
    IF EXISTS (SELECT 1 FROM dbo.AttendanceAdjustmentRequests)
        THROW 51002, N'Adjustment history exists: keep schema and deploy a forward fix.', 1;
    DROP TABLE dbo.AttendanceAdjustmentRequests;
END;
COMMIT;
