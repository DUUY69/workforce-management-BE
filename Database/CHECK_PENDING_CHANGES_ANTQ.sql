-- ============================================================
-- KIỂM TRA: Pending Changes - Tháng trước (tháng 8) vs Tháng 9
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

DECLARE @StoreName NVARCHAR(500) = N'%Nhà Văn Hóa Sinh Viên%';

PRINT N'========== 1. STORE ID & MANAGER ==========';
SELECT
    s.Id AS StoreId,
    s.Name,
    s.ManagerEmployeeId,
    (SELECT e.FullName FROM dbo.Employees e WHERE e.Id = s.ManagerEmployeeId) AS ManagerName,
    s.IsActive
FROM dbo.Stores s
WHERE s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%';

PRINT N'';
PRINT N'========== 2. PENDING CHANGES CHƯA ĐƯỢC ÁP DỤNG (IsApplied = 0) ==========';
SELECT
    pc.Id,
    pc.EmployeeId,
    (SELECT e.FullName FROM dbo.Employees e WHERE e.Id = pc.EmployeeId) AS EmployeeName,
    (SELECT e.EmployeeCode FROM dbo.Employees e WHERE e.Id = pc.EmployeeId) AS EmployeeCode,
    pc.OldPrimaryStoreId,
    (SELECT s.Name FROM dbo.Stores s WHERE s.Id = pc.OldPrimaryStoreId) AS OldStoreName,
    pc.NewPrimaryStoreId,
    (SELECT s.Name FROM dbo.Stores s WHERE s.Id = pc.NewPrimaryStoreId) AS NewStoreName,
    pc.ApplyDate,
    pc.IsApplied,
    pc.CreatedAt,
    pc.CreatedBy,
    CASE 
        WHEN pc.ApplyDate <= CAST(GETUTCDATE() AS DATE) THEN N'⚠️ QUÁ HẠN - cần áp dụng ngay'
        ELSE N'⏳ Chờ đến: ' + CAST(pc.ApplyDate AS NVARCHAR(20))
    END AS [Status]
FROM dbo.EmployeeStorePendingChanges pc
WHERE pc.IsApplied = 0
ORDER BY pc.ApplyDate DESC;

IF NOT EXISTS (SELECT 1 FROM dbo.EmployeeStorePendingChanges WHERE IsApplied = 0)
BEGIN
    PRINT N'✓ Không có pending changes chưa áp dụng';
END

PRINT N'';
PRINT N'========== 3. ĐĂNG KÝ CA THÁNG 8 (2026-08-01 đến 2026-08-31) ==========';
SELECT
    sr.Id,
    sr.WorkDate,
    sr.StartTime,
    sr.EndTime,
    sr.Status,
    e.FullName AS EmployeeName,
    e.EmployeeCode,
    s.Name AS StoreName
FROM dbo.ShiftRegistrations sr
LEFT JOIN dbo.Employees e ON sr.EmployeeId = e.Id
LEFT JOIN dbo.Stores s ON sr.StoreId = s.Id
WHERE (s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%')
  AND sr.WorkDate >= N'2026-08-01' AND sr.WorkDate < N'2026-09-01'
ORDER BY sr.WorkDate DESC;

PRINT N'';
PRINT N'========== 4. ĐĂNG KÝ CA THÁNG 9 (2026-09-01 đến 2026-09-30) ==========';
SELECT
    sr.Id,
    sr.WorkDate,
    sr.StartTime,
    sr.EndTime,
    sr.Status,
    e.FullName AS EmployeeName,
    e.EmployeeCode,
    s.Name AS StoreName
FROM dbo.ShiftRegistrations sr
LEFT JOIN dbo.Employees e ON sr.EmployeeId = e.Id
LEFT JOIN dbo.Stores s ON sr.StoreId = s.Id
WHERE (s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%')
  AND sr.WorkDate >= N'2026-09-01' AND sr.WorkDate < N'2026-10-01'
ORDER BY sr.WorkDate DESC;

PRINT N'';
PRINT N'========== KẾT LUẬN ==========';
PRINT N'• Nếu bảng 2 có dòng nào + ApplyDate <= hôm nay → PENDING CHANGES CHƯA ĐƯỢC ÁP DỤNG!';
PRINT N'• Bảng 3 (tháng 8): Kiểm tra xem NV/CA trước có bao nhiêu';
PRINT N'• Bảng 4 (tháng 9): Kiểm tra xem NV/CA hiện tại có bao nhiêu';
PRINT N'• Nếu bảng 3 có nhưng bảng 4 trống → có thể do store thay đổi chưa áp dụng';
GO
