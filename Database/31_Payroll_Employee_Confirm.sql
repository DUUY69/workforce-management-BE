-- NV xác nhận phiếu lương sau khi QL duyệt; hết hạn → tự xác nhận.
IF COL_LENGTH('dbo.Payrolls', 'EmployeeConfirmDeadline') IS NULL
BEGIN
    ALTER TABLE dbo.Payrolls ADD EmployeeConfirmDeadline DATETIME2 NULL;
END
GO

IF COL_LENGTH('dbo.PayrollDetails', 'EmployeeConfirmStatus') IS NULL
BEGIN
    ALTER TABLE dbo.PayrollDetails ADD EmployeeConfirmStatus NVARCHAR(20) NOT NULL
        CONSTRAINT DF_PayrollDetails_EmpConfirmStatus DEFAULT N'None';
END
GO

IF COL_LENGTH('dbo.PayrollDetails', 'EmployeeConfirmedAt') IS NULL
BEGIN
    ALTER TABLE dbo.PayrollDetails ADD EmployeeConfirmedAt DATETIME2 NULL;
END
GO

PRINT '31_Payroll_Employee_Confirm applied.';
GO
