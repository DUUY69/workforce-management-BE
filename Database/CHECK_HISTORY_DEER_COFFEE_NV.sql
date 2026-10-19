-- ============================================================
-- KIỂM TRA LỊCH SỬ ĐĂNG KÝ CA - NV TẠI DEER COFFEE
-- Tất cả các NV có trong ngày 2026-09-06 (tháng trước + tháng này)
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

DECLARE @StoreName NVARCHAR(500) = N'%Nhà Văn Hóa Sinh Viên%';
DECLARE @CheckMonth INT = 8;  -- Tháng 8 & 9

PRINT N'========== LỊCH SỬ ĐĂNG KÝ CA - NV DEER COFFEE (THÁNG TRƯỚC + THÁNG NÀY) ==========';
PRINT N'Danh sách NV: Cao Thị Diệp Thanh, Trần Thị Bích Đào, Võ Ngọc Trâm, Ngô Hoàng Nam';
PRINT N'';

-- Lấy danh sách EmployeeId của các NV
WITH EmployeeList AS (
    SELECT DISTINCT e.Id, e.EmployeeCode, e.FullName
    FROM dbo.Employees e
    LEFT JOIN dbo.Users u ON e.UserId = u.Id
    WHERE e.FullName IN (N'Cao Thị Diệp Thanh', N'Trần Thị Bích Đào', N'Võ Ngọc Trâm', N'Ngô Hoàng Nam')
)
SELECT
    sr.Id AS ShiftRegId,
    sr.WorkDate,
    sr.StartTime,
    sr.EndTime,
    sr.Status,
    e.EmployeeCode,
    e.FullName AS EmployeeName,
    s.Name AS StoreName,
    sr.CreatedAt,
    MONTH(sr.WorkDate) AS [Month],
    YEAR(sr.WorkDate) AS [Year],
    CASE 
        WHEN sr.Status = 'Approved' THEN N'✓ Duyệt'
        WHEN sr.Status = 'Pending' THEN N'⏳ Chờ'
        WHEN sr.Status = 'Cancelled' THEN N'❌ Hủy'
        ELSE sr.Status
    END AS [StatusVN]
FROM dbo.ShiftRegistrations sr
LEFT JOIN dbo.Employees e ON sr.EmployeeId = e.Id
LEFT JOIN dbo.Stores s ON sr.StoreId = s.Id
LEFT JOIN EmployeeList el ON e.Id = el.Id
WHERE el.Id IS NOT NULL
  AND (s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%')
  AND YEAR(sr.WorkDate) = 2026
  AND MONTH(sr.WorkDate) IN (8, 9)
ORDER BY sr.WorkDate DESC, e.FullName, sr.StartTime;

PRINT N'';
PRINT N'========== TỔNG HỢP THEO NV ==========';
WITH EmployeeList AS (
    SELECT DISTINCT e.Id, e.EmployeeCode, e.FullName
    FROM dbo.Employees e
    LEFT JOIN dbo.Users u ON e.UserId = u.Id
    WHERE e.FullName IN (N'Cao Thị Diệp Thanh', N'Trần Thị Bích Đào', N'Võ Ngọc Trâm', N'Ngô Hoàng Nam')
)
SELECT
    e.FullName AS EmployeeName,
    e.EmployeeCode,
    COUNT(CASE WHEN sr.Status = 'Approved' THEN 1 END) AS ApprovedCount,
    COUNT(CASE WHEN sr.Status = 'Pending' THEN 1 END) AS PendingCount,
    COUNT(CASE WHEN sr.Status = 'Cancelled' THEN 1 END) AS CancelledCount,
    COUNT(*) AS TotalCount,
    MIN(sr.WorkDate) AS EarliestDate,
    MAX(sr.WorkDate) AS LatestDate
FROM dbo.ShiftRegistrations sr
LEFT JOIN dbo.Employees e ON sr.EmployeeId = e.Id
LEFT JOIN dbo.Stores s ON sr.StoreId = s.Id
LEFT JOIN EmployeeList el ON e.Id = el.Id
WHERE el.Id IS NOT NULL
  AND (s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%')
  AND YEAR(sr.WorkDate) = 2026
  AND MONTH(sr.WorkDate) IN (8, 9)
GROUP BY e.Id, e.FullName, e.EmployeeCode
ORDER BY e.FullName;

PRINT N'';
PRINT N'========== KIỂM TRA PENDING CHANGES CÓ CHƯA ÁP DỤNG ==========';
WITH EmployeeList AS (
    SELECT DISTINCT e.Id, e.EmployeeCode, e.FullName
    FROM dbo.Employees e
    LEFT JOIN dbo.Users u ON e.UserId = u.Id
    WHERE e.FullName IN (N'Cao Thị Diệp Thanh', N'Trần Thị Bích Đào', N'Võ Ngọc Trâm', N'Ngô Hoàng Nam')
)
SELECT
    pc.Id,
    pc.EmployeeId,
    el.FullName AS EmployeeName,
    el.EmployeeCode,
    pc.OldPrimaryStoreId,
    (SELECT s.Name FROM dbo.Stores s WHERE s.Id = pc.OldPrimaryStoreId) AS OldStoreName,
    pc.NewPrimaryStoreId,
    (SELECT s.Name FROM dbo.Stores s WHERE s.Id = pc.NewPrimaryStoreId) AS NewStoreName,
    pc.ApplyDate,
    pc.IsApplied,
    CASE 
        WHEN pc.IsApplied = 1 THEN N'✓ Đã áp dụng'
        WHEN pc.ApplyDate <= CAST(GETUTCDATE() AS DATE) THEN N'⚠️ QUÁ HẠN'
        ELSE N'⏳ Chờ: ' + CAST(pc.ApplyDate AS NVARCHAR(20))
    END AS [Status]
FROM dbo.EmployeeStorePendingChanges pc
LEFT JOIN EmployeeList el ON pc.EmployeeId = el.Id
WHERE el.Id IS NOT NULL
ORDER BY pc.ApplyDate DESC;

GO
