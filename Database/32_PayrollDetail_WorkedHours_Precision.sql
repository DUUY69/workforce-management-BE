-- Giữ đủ phút khi lưu tổng giờ trên bảng lương (103h55p = 6235/60).
IF COL_LENGTH('dbo.PayrollDetails', 'WorkedHours') IS NOT NULL
BEGIN
    ALTER TABLE dbo.PayrollDetails ALTER COLUMN WorkedHours DECIMAL(12,6) NOT NULL;
END
GO

PRINT '32_PayrollDetail_WorkedHours_Precision applied.';
GO
