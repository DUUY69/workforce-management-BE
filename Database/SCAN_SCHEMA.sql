-- ============================================================
-- SCAN: Kiểm tra cấu trúc bảng - tìm các cột thực tế
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'╔════════════════════════════════════════════════════════════════╗';
PRINT N'║              SCAN SCHEMA - Tìm Các Cột Thực Tế                 ║';
PRINT N'╚════════════════════════════════════════════════════════════════╝';

PRINT N'';
PRINT N'━━━ Cấu Trúc Bảng Employees ━━━';
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'Employees'
ORDER BY ORDINAL_POSITION;

PRINT N'';
PRINT N'━━━ Cấu Trúc Bảng PayrollDetails ━━━';
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'PayrollDetails'
ORDER BY ORDINAL_POSITION;

PRINT N'';
PRINT N'━━━ Cấu Trúc Bảng Payrolls ━━━';
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'Payrolls'
ORDER BY ORDINAL_POSITION;

PRINT N'';
PRINT N'━━━ Cấu Trúc Bảng Stores ━━━';
SELECT COLUMN_NAME, DATA_TYPE, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'Stores'
ORDER BY ORDINAL_POSITION;

PRINT N'';
PRINT N'━━━ Sample dữ liệu Employees (5 dòng đầu) ━━━';
SELECT TOP 5 * FROM dbo.Employees;

PRINT N'';
PRINT N'━━━ Sample dữ liệu PayrollDetails (3 dòng đầu) ━━━';
SELECT TOP 3 * FROM dbo.PayrollDetails;

PRINT N'';
PRINT N'✅ Kiểm tra xong - xem kết quả ở trên để tìm cột thực tế';

GO
