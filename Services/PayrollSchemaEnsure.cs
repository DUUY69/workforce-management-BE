using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

/// <summary>
/// Bỏ UNIQUE (StoreId,Month,Year) + tạo PayrollAuditLogs nếu chưa có (SQL Server).
/// </summary>
public static class PayrollSchemaEnsure
{
	public static async Task EnsureAsync(IServiceProvider services)
	{
		using var scope = services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
		try
		{
			var provider = db.Database.ProviderName ?? "";
			if (!provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
				return;

			await db.Database.ExecuteSqlRawAsync(@"
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UQ_Payrolls' AND object_id = OBJECT_ID(N'dbo.Payrolls')
)
    ALTER TABLE dbo.Payrolls DROP CONSTRAINT UQ_Payrolls;

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Payrolls_StoreId_Month_Year' AND object_id = OBJECT_ID(N'dbo.Payrolls')
)
    DROP INDEX IX_Payrolls_StoreId_Month_Year ON dbo.Payrolls;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_Payrolls_Store_Period_Created' AND object_id = OBJECT_ID(N'dbo.Payrolls')
)
    CREATE INDEX IX_Payrolls_Store_Period_Created
        ON dbo.Payrolls (StoreId, [Year], [Month], CreatedAt DESC);

IF NOT EXISTS (SELECT * FROM sys.objects WHERE name = N'PayrollAuditLogs' AND type = N'U')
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

IF COL_LENGTH('dbo.PayrollDetails', 'SalaryType') IS NULL
    ALTER TABLE dbo.PayrollDetails ADD SalaryType NVARCHAR(20) NOT NULL CONSTRAINT DF_PayrollDetails_SalaryType DEFAULT N'Hourly';

IF COL_LENGTH('dbo.PayrollDetails', 'AttendanceDays') IS NULL
    ALTER TABLE dbo.PayrollDetails ADD AttendanceDays DECIMAL(5,2) NOT NULL CONSTRAINT DF_PayrollDetails_AttendanceDays DEFAULT 0;

IF COL_LENGTH('dbo.Payrolls', 'EmployeeConfirmDeadline') IS NULL
    ALTER TABLE dbo.Payrolls ADD EmployeeConfirmDeadline DATETIME2 NULL;

IF COL_LENGTH('dbo.PayrollDetails', 'EmployeeConfirmStatus') IS NULL
    ALTER TABLE dbo.PayrollDetails ADD EmployeeConfirmStatus NVARCHAR(20) NOT NULL CONSTRAINT DF_PayrollDetails_EmpConfirmStatus DEFAULT N'None';

IF COL_LENGTH('dbo.PayrollDetails', 'EmployeeConfirmedAt') IS NULL
    ALTER TABLE dbo.PayrollDetails ADD EmployeeConfirmedAt DATETIME2 NULL;

-- Giữ đủ phút khi lưu tổng giờ (vd 103h55p = 103.9167) — không còn DECIMAL(7,2).
IF COL_LENGTH('dbo.PayrollDetails', 'WorkedHours') IS NOT NULL
BEGIN
    ALTER TABLE dbo.PayrollDetails ALTER COLUMN WorkedHours DECIMAL(12,6) NOT NULL;
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE name = N'PayrollDetailAllowances' AND type = N'U')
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

IF NOT EXISTS (SELECT * FROM sys.objects WHERE name = N'Holidays' AND type = N'U')
BEGIN
    CREATE TABLE dbo.Holidays (
        Id INT IDENTITY(1,1) PRIMARY KEY,
        [Date] DATE NOT NULL,
        Name NVARCHAR(200) NOT NULL,
        Multiplier DECIMAL(4,2) NOT NULL CONSTRAINT DF_Holidays_Multiplier DEFAULT 3.0,
        IsActive BIT NOT NULL CONSTRAINT DF_Holidays_IsActive DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_Holidays_CreatedAt DEFAULT SYSUTCDATETIME()
    );
    CREATE UNIQUE INDEX IX_Holidays_Date ON dbo.Holidays ([Date]);
END

");
		}
		catch (Exception ex)
		{
			Console.WriteLine($"[PayrollSchemaEnsure] skipped/failed: {ex.Message}");
		}
	}
}
