SET XACT_ABORT ON;
DECLARE @ExpectedDatabase sysname = N'CHANGE_ME';
IF DB_NAME() <> @ExpectedDatabase THROW 51000, N'Wrong database.', 1;
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.SalaryChangeRequests',N'U') IS NOT NULL
BEGIN
 IF EXISTS (SELECT 1 FROM dbo.SalaryChangeRequests) THROW 51002, N'Approval history exists: keep schema and deploy a forward fix.', 1;
 DROP TABLE dbo.SalaryChangeRequests;
END;
-- Keep salary unique index: it protects existing data and is safe for old Admin writes.
COMMIT;
