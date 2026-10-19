-- ============================================================
-- 26_Compare_Expected_vs_Payable.sql
-- Đối chiếu DỰ KIẾN (ca Approved) vs CẦN TRẢ (Attendance Confirmed)
-- DB: WorkforceManagement · Dashboard Tháng / Báo cáo
--
-- Lưu ý: WorkedHours KHÔNG lưu cột DB — tính từ CheckIn/CheckOut
--        giống AttendanceRules.CalcWorkedHours (phút/60, ROUND 2).
--
-- Chạy:
--   sqlcmd -S "SERVER" -d WorkforceManagement -E -i 26_Compare_Expected_vs_Payable.sql
-- Đổi @Year / @Month bên dưới nếu cần.
-- ============================================================
USE WorkforceManagement;
GO
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

DECLARE @Year  INT = 2026;
DECLARE @Month INT = 7;
DECLARE @From  DATE = DATEFROMPARTS(@Year, @Month, 1);
DECLARE @To    DATE = EOMONTH(@From);
DECLARE @OtMult DECIMAL(9,4) = 1.5;

PRINT N'========== THAM SỐ ==========';
PRINT CONCAT(N'Kỳ: ', CONVERT(VARCHAR(10), @From, 103), N' → ', CONVERT(VARCHAR(10), @To, 103));
PRINT N'';

/* ----- Hệ số lương hiệu lực đầu tháng (EffectiveFrom <= @From) ----- */
IF OBJECT_ID('tempdb..#Coef') IS NOT NULL DROP TABLE #Coef;
;WITH Ranked AS (
    SELECT
        sc.EmployeeId,
        sc.SalaryType,
        sc.BaseSalaryPerHour AS Rate,
        CASE WHEN sc.Coefficient > 0 THEN sc.Coefficient ELSE 1 END AS Coefficient,
        ROW_NUMBER() OVER (
            PARTITION BY sc.EmployeeId
            ORDER BY sc.EffectiveFrom DESC, sc.CreatedAt DESC
        ) AS rn
    FROM dbo.SalaryCoefficients sc
    WHERE sc.EffectiveFrom <= @From
)
SELECT EmployeeId, SalaryType, Rate, Coefficient
INTO #Coef
FROM Ranked WHERE rn = 1;

/* ----- Attendance confirm + giờ làm ----- */
IF OBJECT_ID('tempdb..#Att') IS NOT NULL DROP TABLE #Att;
SELECT
    a.Id,
    a.EmployeeId,
    a.StoreId,
    a.WorkDate,
    a.OvertimeHours,
    CAST(ROUND(
        CASE
            WHEN a.CheckOut IS NULL THEN 0
            WHEN CAST(a.CheckOut AS DATETIME) <= CAST(a.CheckIn AS DATETIME) THEN 0
            ELSE DATEDIFF(MINUTE, CAST(a.CheckIn AS DATETIME), CAST(a.CheckOut AS DATETIME)) / 60.0
        END
    , 2) AS DECIMAL(18,2)) AS WorkedHours
INTO #Att
FROM dbo.Attendances a
WHERE a.WorkDate BETWEEN @From AND @To
  AND a.Status = N'Worked'
  AND a.ReviewStatus = N'Confirmed'
  AND a.CheckOut IS NOT NULL;

/* ----- Ca hợp NV × CH ----- */
IF OBJECT_ID('tempdb..#AttES') IS NOT NULL DROP TABLE #AttES;
SELECT
    EmployeeId,
    StoreId,
    WorkDate,
    SUM(WorkedHours) AS DayHours,
    SUM(OvertimeHours) AS DayOt
INTO #AttDay
FROM #Att
GROUP BY EmployeeId, StoreId, WorkDate;

SELECT
    EmployeeId,
    StoreId,
    SUM(DayHours) AS WorkedHours,
    SUM(DayOt) AS OvertimeHours,
    SUM(CASE WHEN DayHours / 8.0 > 1 THEN 1.0 ELSE DayHours / 8.0 END) AS CongRaw,
    COUNT(*) AS WorkedDaysCount
INTO #AttES
FROM #AttDay
GROUP BY EmployeeId, StoreId;

DROP TABLE #AttDay;

/* ----- Cần trả (công thức gần ReportsController) ----- */
IF OBJECT_ID('tempdb..#Payable') IS NOT NULL DROP TABLE #Payable;
SELECT
    es.EmployeeId,
    es.StoreId,
    e.EmployeeCode,
    e.FullName,
    s.Name AS StoreName,
    ISNULL(c.SalaryType, N'Hourly') AS SalaryType,
    ISNULL(c.Rate, 0) AS Rate,
    ISNULL(c.Coefficient, 1) AS Coefficient,
    ROUND(es.WorkedHours, 2) AS WorkedHours,
    ROUND(es.OvertimeHours, 2) AS OvertimeHours,
    CAST(ROUND(
        CASE
            WHEN ISNULL(c.SalaryType, N'Hourly') = N'Monthly' THEN
                CASE
                    WHEN es.WorkedHours >= 26 * 8 AND es.CongRaw < 26 THEN 26
                    ELSE es.CongRaw
                END
            ELSE es.WorkedDaysCount
        END
    , 2) AS DECIMAL(18,2)) AS Cong
INTO #PayableBase
FROM #AttES es
INNER JOIN dbo.Employees e ON e.Id = es.EmployeeId
INNER JOIN dbo.Stores s ON s.Id = es.StoreId
LEFT JOIN #Coef c ON c.EmployeeId = es.EmployeeId;

SELECT
    p.*,
    CAST(ROUND(
        CASE
            WHEN p.SalaryType = N'Monthly' THEN
                (p.Rate * p.Cong / 26.0 * p.Coefficient)
                + CASE WHEN p.OvertimeHours > 0 AND p.Rate > 0
                       THEN p.OvertimeHours * (p.Rate / (26.0 * 8.0) * p.Coefficient) * @OtMult
                       ELSE 0 END
            ELSE
                ((p.WorkedHours - p.OvertimeHours) * p.Rate * p.Coefficient)
                + (p.OvertimeHours * p.Rate * p.Coefficient * @OtMult)
        END
    , 0) AS DECIMAL(18,0)) AS CanTra
INTO #Payable
FROM #PayableBase p;

DROP TABLE #PayableBase;

/* ----- Ca Approved + giờ ca ----- */
IF OBJECT_ID('tempdb..#Shift') IS NOT NULL DROP TABLE #Shift;
SELECT
    r.EmployeeId,
    r.StoreId,
    r.WorkDate,
    CAST(ROUND(
        CASE
            WHEN r.EndTime > r.StartTime
                THEN DATEDIFF(MINUTE, CAST(r.StartTime AS DATETIME), CAST(r.EndTime AS DATETIME)) / 60.0
            ELSE
                (DATEDIFF(MINUTE, CAST(r.StartTime AS DATETIME), CAST('23:59:59' AS DATETIME))
                 + 1
                 + DATEDIFF(MINUTE, CAST('00:00:00' AS DATETIME), CAST(r.EndTime AS DATETIME))) / 60.0
        END
    , 2) AS DECIMAL(18,2)) AS ShiftHours
INTO #Shift
FROM dbo.ShiftRegistrations r
WHERE r.WorkDate BETWEEN @From AND @To
  AND r.Status = N'Approved';

IF OBJECT_ID('tempdb..#Expected') IS NOT NULL DROP TABLE #Expected;
SELECT
    se.EmployeeId,
    se.StoreId,
    ISNULL(c.SalaryType, N'Hourly') AS SalaryType,
    ISNULL(c.Rate, 0) AS Rate,
    ISNULL(c.Coefficient, 1) AS Coefficient,
    se.PlannedHours,
    se.PlannedDays,
    CAST(ROUND(
        CASE
            WHEN ISNULL(c.SalaryType, N'Hourly') = N'Monthly' THEN
                ISNULL(c.Rate, 0) * (
                    CASE
                        WHEN se.PlannedHours / 8.0 > 26 THEN 26
                        WHEN se.PlannedHours / 8.0 > se.PlannedDays THEN CAST(se.PlannedDays AS DECIMAL(18,4))
                        ELSE se.PlannedHours / 8.0
                    END
                ) / 26.0 * ISNULL(c.Coefficient, 1)
            ELSE
                se.PlannedHours * ISNULL(c.Rate, 0) * ISNULL(c.Coefficient, 1)
        END
    , 0) AS DECIMAL(18,0)) AS DuKien
INTO #Expected
FROM (
    SELECT EmployeeId, StoreId,
           SUM(ShiftHours) AS PlannedHours,
           COUNT(DISTINCT WorkDate) AS PlannedDays
    FROM #Shift
    GROUP BY EmployeeId, StoreId
) se
LEFT JOIN #Coef c ON c.EmployeeId = se.EmployeeId;

-- ========== 1) TỔNG THÁNG ==========
PRINT N'=== 1) TỔNG THÁNG ===';
SELECT
    (SELECT COUNT(*) FROM #Att) AS SoBanGhiConfirm,
    (SELECT COUNT(DISTINCT EmployeeId) FROM #Att) AS SoNvCoCong,
    (SELECT ROUND(SUM(WorkedHours), 1) FROM #Att) AS TongGioConfirm,
    (SELECT ROUND(SUM(OvertimeHours), 1) FROM #Att) AS TongOtConfirm,
    (SELECT SUM(CanTra) FROM #Payable) AS CanTra_TheoCongConfirm,
    (SELECT ROUND(SUM(ShiftHours), 1) FROM #Shift) AS TongGioCaDuyet,
    (SELECT SUM(DuKien) FROM #Expected) AS DuKien_TheoCaDuyet,
    CAST(
        CASE WHEN (SELECT NULLIF(SUM(DuKien), 0) FROM #Expected) IS NOT NULL
             THEN ROUND(100.0 * (SELECT SUM(CanTra) FROM #Payable)
                        / (SELECT SUM(DuKien) FROM #Expected), 1)
             ELSE NULL END
    AS DECIMAL(9,1)) AS CanTra_Pct_Cua_DuKien;

PRINT N'';
PRINT N'Giải thích:';
PRINT N'- CanTra_TheoCongConfirm ≈ Dashboard «Cần trả» (chỉ Attendance Confirmed).';
PRINT N'- DuKien_TheoCaDuyet ≈ nếu trả đủ theo giờ ca Approved (xấp xỉ).';
PRINT N'- 2 số GẦN NHAU = hầu hết ca đã confirm đủ giờ ≈ lịch → bình thường.';
PRINT N'- Chart 7 ngày «Dự kiến ca» vs «Cần trả» sát nhau cùng lý do.';
PRINT N'- Số Tháng trước đổi nhãn từ «Ước tính» → «Cần trả» VẪN CÙNG CÔNG THỨC confirm.';
PRINT N'';

-- ========== 2) THEO CỬA HÀNG ==========
PRINT N'=== 2) THEO CỬA HÀNG ===';
SELECT
    s.Name AS StoreName,
    COUNT(DISTINCT p.EmployeeId) AS NV,
    ROUND(SUM(p.WorkedHours), 1) AS GioConfirm,
    SUM(p.CanTra) AS CanTra,
    ISNULL(ex.DuKien, 0) AS DuKienCa,
    ISNULL(ex.DuKien, 0) - SUM(p.CanTra) AS Chenh_DuKien_Tru_CanTra
FROM #Payable p
INNER JOIN dbo.Stores s ON s.Id = p.StoreId
LEFT JOIN (
    SELECT StoreId, SUM(DuKien) AS DuKien FROM #Expected GROUP BY StoreId
) ex ON ex.StoreId = p.StoreId
GROUP BY s.Name, ex.DuKien
ORDER BY CanTra DESC;

PRINT N'';

-- ========== 3) 7 NGÀY GẦN NHẤT ==========
PRINT N'=== 3) 7 NGÀY GẦN NHẤT TRONG KỲ (giống chart) ===';
DECLARE @ChartTo   DATE = CASE WHEN CAST(GETDATE() AS DATE) < @To THEN CAST(GETDATE() AS DATE) ELSE @To END;
DECLARE @ChartFrom DATE = DATEADD(DAY, -6, @ChartTo);
;WITH Days AS (
    SELECT DATEADD(DAY, v.number, @ChartFrom) AS d
    FROM master..spt_values v
    WHERE v.type = 'P' AND v.number BETWEEN 0 AND 6
      AND DATEADD(DAY, v.number, @ChartFrom) BETWEEN @From AND @To
)
SELECT
    CONVERT(VARCHAR(5), d.d, 103) AS Ngay,
    ISNULL(sp.GioCa, 0) AS GioCaDuyet,
    ISNULL(sp.DuKienNgay, 0) AS DuKienCa,
    ISNULL(sc.Gio, 0) AS GioConfirm,
    ISNULL(sc.CanTraNgay, 0) AS CanTra,
    ISNULL(sp.DuKienNgay, 0) - ISNULL(sc.CanTraNgay, 0) AS Chenh
FROM Days d
OUTER APPLY (
    SELECT
        ROUND(SUM(sh.ShiftHours), 1) AS GioCa,
        SUM(CAST(ROUND(
            CASE WHEN ISNULL(c.SalaryType, N'Hourly') = N'Monthly'
                 THEN (ISNULL(c.Rate,0) / 26.0) * (sh.ShiftHours / 8.0) * ISNULL(c.Coefficient,1)
                 ELSE sh.ShiftHours * ISNULL(c.Rate,0) * ISNULL(c.Coefficient,1)
            END
        , 0) AS DECIMAL(18,0))) AS DuKienNgay
    FROM #Shift sh
    LEFT JOIN #Coef c ON c.EmployeeId = sh.EmployeeId
    WHERE sh.WorkDate = d.d
) sp
OUTER APPLY (
    SELECT
        ROUND(SUM(a.WorkedHours), 1) AS Gio,
        SUM(CAST(ROUND(
            CASE WHEN ISNULL(c.SalaryType, N'Hourly') = N'Monthly'
                 THEN (ISNULL(c.Rate,0) / 26.0) * (a.WorkedHours / 8.0) * ISNULL(c.Coefficient,1)
                 ELSE a.WorkedHours * ISNULL(c.Rate,0) * ISNULL(c.Coefficient,1)
            END
        , 0) AS DECIMAL(18,0))) AS CanTraNgay
    FROM #Att a
    LEFT JOIN #Coef c ON c.EmployeeId = a.EmployeeId
    WHERE a.WorkDate = d.d
) sc
ORDER BY d.d;

PRINT N'';

-- ========== 4) SPOT NV031 Phong ==========
PRINT N'=== 4) SPOT-CHECK NV031 Đỗ Duy Phong ===';
SELECT
    p.EmployeeCode,
    p.FullName,
    p.StoreName,
    p.SalaryType,
    p.Rate,
    p.Cong,
    p.WorkedHours,
    p.OvertimeHours,
    p.CanTra AS CanTra_SQL,
    CAST(ROUND(10000000.0 * 17.0 / 26.0, 0) AS DECIMAL(18,0)) AS Base_17cong_10tr,
    CAST(ROUND(0.6 * (10000000.0 / (26.0 * 8.0)) * 1.5, 0) AS DECIMAL(18,0)) AS Ot_0_6h,
    CAST(ROUND(10000000.0 * 17.0 / 26.0, 0)
       + ROUND(0.6 * (10000000.0 / (26.0 * 8.0)) * 1.5, 0) AS DECIMAL(18,0)) AS KyVong_UI_6583895
FROM #Payable p
WHERE p.EmployeeCode = N'NV031';

PRINT N'Dashboard ~6.583.895 = 10tr × 17/26 + OT — đúng theo công confirm, không phải full 10tr.';
PRINT N'';

-- ========== 5) Rate = 0 ==========
PRINT N'=== 5) NV có giờ nhưng Rate = 0 (kéo tổng xuống) ===';
SELECT EmployeeCode, FullName, StoreName, WorkedHours, SalaryType, Rate, CanTra
FROM #Payable
WHERE WorkedHours > 0 AND ISNULL(Rate, 0) = 0
ORDER BY WorkedHours DESC;

PRINT N'';

-- ========== 6) Đối chiếu KPI UI ==========
PRINT N'=== 6) ĐỐI CHIẾU KPI DASHBOARD 185.206.209 ===';
SELECT
    (SELECT SUM(CanTra) FROM #Payable) AS CanTra_SQL,
    CAST(185206209 AS DECIMAL(18,0)) AS CanTra_UI_Paste,
    (SELECT SUM(CanTra) FROM #Payable) - 185206209 AS Chenh_SQL_vs_UI,
    (SELECT ROUND(SUM(WorkedHours), 1) FROM #Att) AS Gio_SQL,
    CAST(7683.3 AS DECIMAL(18,1)) AS Gio_UI,
    (SELECT COUNT(DISTINCT EmployeeId) FROM #Att) AS Nv_SQL,
    125 AS Nv_UI;

PRINT N'Chenh ≈ 0 → SQL khớp Dashboard. Lệch nhỏ = làm tròn từng NV / OT mult CH.';
PRINT N'XONG.';
GO
