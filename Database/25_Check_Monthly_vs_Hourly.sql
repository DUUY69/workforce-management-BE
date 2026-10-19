-- ============================================================
-- Kiểm tra NV bị tính lương theo GIỜ (Hourly) thay vì theo THÁNG (Monthly)
-- Chạy trên SQL Server: DB WorkforceManagement (prod/local)
--
-- Kỳ vọng:
--   - Role Manager (QL)  → nên gắn bậc SM1 / SM2 / SM3 (Monthly)
--   - Trưởng ca         → nên gắn bậc SL (Monthly)
--   - NV thường         → Hourly (SL1/SL2/SL3 hoặc hệ số giờ)
-- ============================================================
USE WorkforceManagement;
GO
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

PRINT N'=== 1) Bậc lương Monthly đang có trong hệ thống ===';
SELECT Code, Label, [Type], [Value], IsActive
FROM dbo.SalaryGrades
WHERE [Type] = N'Monthly'
ORDER BY Code;
GO

PRINT N'=== 2) Hệ số lương HIỆN HÀNH của từng NV (bản ghi EffectiveFrom mới nhất) ===';
;WITH LatestCoef AS (
    SELECT
        sc.*,
        ROW_NUMBER() OVER (
            PARTITION BY sc.EmployeeId
            ORDER BY sc.EffectiveFrom DESC, sc.CreatedAt DESC
        ) AS rn
    FROM dbo.SalaryCoefficients sc
)
SELECT
    e.Id              AS EmployeeId,
    e.EmployeeCode,
    e.FullName,
    u.Role,
    u.Username,
    lc.SalaryType,
    lc.BaseSalaryPerHour AS RateOrMonthlyValue,
    lc.Coefficient,
    lc.EffectiveFrom,
    sg.Code           AS MatchedGradeCode,
    sg.Label          AS MatchedGradeLabel,
    CASE
        WHEN u.Role = N'Manager' AND ISNULL(lc.SalaryType, N'Hourly') <> N'Monthly'
            THEN N'⚠ QL đang Hourly — nên gán SM1/SM2/SM3'
        WHEN ISNULL(lc.SalaryType, N'Hourly') = N'Monthly'
            THEN N'OK Monthly'
        WHEN lc.EmployeeId IS NULL
            THEN N'⚠ Chưa có hệ số lương'
        ELSE N'Hourly (NV thường — OK nếu không phải Trưởng ca)'
    END AS CheckNote
FROM dbo.Employees e
INNER JOIN dbo.Users u ON u.Id = e.UserId
LEFT JOIN LatestCoef lc ON lc.EmployeeId = e.Id AND lc.rn = 1
LEFT JOIN dbo.SalaryGrades sg
    ON sg.IsActive = 1
   AND sg.[Type] = lc.SalaryType
   AND sg.[Value] = lc.BaseSalaryPerHour
WHERE e.IsActive = 1
ORDER BY
    CASE
        WHEN u.Role = N'Manager' AND ISNULL(lc.SalaryType, N'Hourly') <> N'Monthly' THEN 0
        WHEN lc.EmployeeId IS NULL THEN 1
        WHEN lc.SalaryType = N'Monthly' THEN 2
        ELSE 3
    END,
    u.Role,
    e.FullName;
GO

PRINT N'=== 3) DANH SÁCH CẦN SỬA: QL (Manager) đang bị tính theo GIỜ ===';
;WITH LatestCoef AS (
    SELECT
        sc.*,
        ROW_NUMBER() OVER (
            PARTITION BY sc.EmployeeId
            ORDER BY sc.EffectiveFrom DESC, sc.CreatedAt DESC
        ) AS rn
    FROM dbo.SalaryCoefficients sc
)
SELECT
    e.Id AS EmployeeId,
    e.EmployeeCode,
    e.FullName,
    u.Username,
    u.Role,
    ISNULL(lc.SalaryType, N'(chưa có)') AS CurrentSalaryType,
    lc.BaseSalaryPerHour AS CurrentValue,
    lc.EffectiveFrom
FROM dbo.Employees e
INNER JOIN dbo.Users u ON u.Id = e.UserId
LEFT JOIN LatestCoef lc ON lc.EmployeeId = e.Id AND lc.rn = 1
WHERE e.IsActive = 1
  AND u.Role = N'Manager'
  AND (lc.EmployeeId IS NULL OR ISNULL(lc.SalaryType, N'Hourly') <> N'Monthly')
ORDER BY e.FullName;
GO

PRINT N'=== 4) Tất cả NV đang Monthly (đã gán đúng kiểu tháng) ===';
;WITH LatestCoef AS (
    SELECT
        sc.*,
        ROW_NUMBER() OVER (
            PARTITION BY sc.EmployeeId
            ORDER BY sc.EffectiveFrom DESC, sc.CreatedAt DESC
        ) AS rn
    FROM dbo.SalaryCoefficients sc
)
SELECT
    e.EmployeeCode,
    e.FullName,
    u.Role,
    lc.BaseSalaryPerHour AS MonthlySalary,
    lc.Coefficient,
    lc.EffectiveFrom,
    sg.Code AS GradeCode,
    sg.Label AS GradeLabel
FROM dbo.Employees e
INNER JOIN dbo.Users u ON u.Id = e.UserId
INNER JOIN LatestCoef lc ON lc.EmployeeId = e.Id AND lc.rn = 1
LEFT JOIN dbo.SalaryGrades sg
    ON sg.IsActive = 1 AND sg.[Type] = N'Monthly' AND sg.[Value] = lc.BaseSalaryPerHour
WHERE e.IsActive = 1
  AND lc.SalaryType = N'Monthly'
ORDER BY u.Role, e.FullName;
GO

PRINT N'=== 5) Tóm tắt số lượng ===';
;WITH LatestCoef AS (
    SELECT
        sc.EmployeeId,
        sc.SalaryType,
        ROW_NUMBER() OVER (
            PARTITION BY sc.EmployeeId
            ORDER BY sc.EffectiveFrom DESC, sc.CreatedAt DESC
        ) AS rn
    FROM dbo.SalaryCoefficients sc
)
SELECT
    COUNT(*) AS TongNVActive,
    SUM(CASE WHEN u.Role = N'Manager' THEN 1 ELSE 0 END) AS SoQL,
    SUM(CASE WHEN u.Role = N'Manager' AND ISNULL(lc.SalaryType, N'Hourly') = N'Monthly' THEN 1 ELSE 0 END) AS QL_Monthly_OK,
    SUM(CASE WHEN u.Role = N'Manager' AND (lc.EmployeeId IS NULL OR ISNULL(lc.SalaryType, N'Hourly') <> N'Monthly') THEN 1 ELSE 0 END) AS QL_Sai_Hourly,
    SUM(CASE WHEN ISNULL(lc.SalaryType, N'Hourly') = N'Monthly' THEN 1 ELSE 0 END) AS Tong_Monthly,
    SUM(CASE WHEN ISNULL(lc.SalaryType, N'Hourly') = N'Hourly' OR lc.EmployeeId IS NULL THEN 1 ELSE 0 END) AS Tong_Hourly_hoac_chua_gan
FROM dbo.Employees e
INNER JOIN dbo.Users u ON u.Id = e.UserId
LEFT JOIN LatestCoef lc ON lc.EmployeeId = e.Id AND lc.rn = 1
WHERE e.IsActive = 1;
GO

PRINT N'Done. Xem kết quả phần 3 = danh sách cần sửa trên UI (Hồ sơ NV → hệ số lương → chọn bậc SM1/SM2/SM3 hoặc SL).';
PRINT N'Lưu ý: Trưởng ca nếu Role=Employee thì script phần 3 không bắt — kiểm tra thủ công phần 2 theo tên/chức danh hoặc gán bậc SL trên UI.';
GO
