-- Cho phép nhiều bảng lương cùng cửa hàng / tháng / năm (mỗi lần «Tính lương» = 1 bản mới).
-- Thêm bảng log tạo / đổi trạng thái / sửa dòng.

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'UQ_Payrolls' AND object_id = OBJECT_ID(N'dbo.Payrolls')
)
BEGIN
    ALTER TABLE dbo.Payrolls DROP CONSTRAINT UQ_Payrolls;
END
GO

-- EF Core unique index name (nếu đã tạo bằng Ensure/Migrate)
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_Payrolls_StoreId_Month_Year' AND object_id = OBJECT_ID(N'dbo.Payrolls')
)
BEGIN
    DROP INDEX IX_Payrolls_StoreId_Month_Year ON dbo.Payrolls;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Payrolls_Store_Period_Created' AND object_id = OBJECT_ID(N'dbo.Payrolls'))
BEGIN
    CREATE INDEX IX_Payrolls_Store_Period_Created
        ON dbo.Payrolls (StoreId, [Year], [Month], CreatedAt DESC);
END
GO

IF NOT EXISTS (SELECT * FROM sys.objects WHERE name = 'PayrollAuditLogs' AND type = 'U')
BEGIN
    CREATE TABLE dbo.PayrollAuditLogs (
        Id          INT IDENTITY(1,1) PRIMARY KEY,
        PayrollId   INT NOT NULL REFERENCES dbo.Payrolls(Id) ON DELETE CASCADE,
        Action      NVARCHAR(40) NOT NULL,
        FromStatus  NVARCHAR(20) NULL,
        ToStatus    NVARCHAR(20) NULL,
        Message     NVARCHAR(1000) NULL,
        ChangedBy   INT NOT NULL REFERENCES dbo.Users(Id),
        CreatedAt   DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_PayrollAuditLogs_PayrollId ON dbo.PayrollAuditLogs (PayrollId, CreatedAt DESC);
END
GO

PRINT '29_Payroll_Versions_And_Audit applied.';
GO
