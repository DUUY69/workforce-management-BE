-- 36_PayrollDetail_Allowances.sql
-- Bảng chi tiết các khoản phụ cấp (giao hàng theo lượt 8k, gửi xe, cơm, v.v.)
IF OBJECT_ID('dbo.PayrollDetailAllowances', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PayrollDetailAllowances (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        PayrollDetailId INT NOT NULL REFERENCES dbo.PayrollDetails(Id) ON DELETE CASCADE,
        Code NVARCHAR(50) NOT NULL DEFAULT 'DELIVERY',
        Name NVARCHAR(100) NOT NULL DEFAULT N'Giao hàng',
        CalculationType NVARCHAR(20) NOT NULL DEFAULT 'PerUnit',
        Quantity DECIMAL(10,2) NOT NULL DEFAULT 0,
        UnitPrice DECIMAL(18,2) NOT NULL DEFAULT 8000,
        Amount DECIMAL(18,2) NOT NULL DEFAULT 0,
        Note NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        UpdatedAt DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
    CREATE INDEX IX_PayrollDetailAllowances_PayrollDetailId ON dbo.PayrollDetailAllowances(PayrollDetailId);
END
GO

