-- ============================================================
-- Bậc lương Monthly: Trưởng ca + QL SM1/SM2/SM3
-- Công thức: 8h/ngày = 1 công; đủ 26 công = full tháng
-- Chạy trên DB WorkforceManagement (SQL Server)
-- ============================================================
USE WorkforceManagement;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

MERGE dbo.SalaryGrades AS t
USING (VALUES
    (N'SL',  N'Trưởng ca',              CAST(6000000 AS DECIMAL(18,2)), N'Monthly',
     N'6tr/26 công/tháng. 8h = 1 công. KPI điều chỉnh qua Thưởng/Khấu trừ khi duyệt lương.'),
    (N'SM1', N'Store Manager cấp 1',    CAST(8000000 AS DECIMAL(18,2)), N'Monthly',
     N'8tr/26 công/tháng. Tính theo công (8h/ngày).'),
    (N'SM2', N'Store Manager cấp 2',    CAST(9000000 AS DECIMAL(18,2)), N'Monthly',
     N'9tr/26 công/tháng. Tính theo công (8h/ngày).'),
    (N'SM3', N'Store Manager cấp 3',    CAST(10000000 AS DECIMAL(18,2)), N'Monthly',
     N'10tr/26 công/tháng. Tính theo công (8h/ngày).')
) AS s(Code, Label, Value, Type, RaiseConditionNote)
ON t.Code = s.Code
WHEN MATCHED THEN UPDATE SET
    t.Label = s.Label,
    t.Value = s.Value,
    t.Type = s.Type,
    t.IsActive = 1,
    t.RaiseConditionNote = s.RaiseConditionNote,
    t.UpdatedAt = SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (Code, Label, Value, Type, IsActive, MinTenureMonths, MinWorkedHours, RaiseConditionNote, CreatedAt)
VALUES (s.Code, s.Label, s.Value, s.Type, 1, 0, 0, s.RaiseConditionNote, SYSUTCDATETIME());
GO

-- Chuẩn hóa giờ công/ngày = 8 cho mọi CH (nếu đang lệch)
UPDATE dbo.Stores
SET StandardWorkHoursPerDay = 8
WHERE StandardWorkHoursPerDay IS NULL OR StandardWorkHoursPerDay <= 0 OR StandardWorkHoursPerDay <> 8;
GO

PRINT N'Done: SalaryGrades SL/SM1/SM2/SM3 + StandardWorkHoursPerDay=8';
GO
