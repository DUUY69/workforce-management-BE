-- Thêm loại lương + số ngày có mặt trên dòng bảng lương
IF COL_LENGTH('dbo.PayrollDetails', 'SalaryType') IS NULL
BEGIN
    ALTER TABLE dbo.PayrollDetails ADD SalaryType NVARCHAR(20) NOT NULL
        CONSTRAINT DF_PayrollDetails_SalaryType DEFAULT N'Hourly';
END
GO

IF COL_LENGTH('dbo.PayrollDetails', 'AttendanceDays') IS NULL
BEGIN
    ALTER TABLE dbo.PayrollDetails ADD AttendanceDays DECIMAL(5,2) NOT NULL
        CONSTRAINT DF_PayrollDetails_AttendanceDays DEFAULT 0;
END
GO

PRINT '30_PayrollDetail_SalaryType_AttendanceDays applied.';
GO
