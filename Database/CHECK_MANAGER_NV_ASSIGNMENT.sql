-- ============================================================
-- KIỂM TRA LIÊN KẾT QUẢN LÝ + NV - CỬA HÀNG
-- Xem an.tq và các NV có được xếp đúng cửa hàng không
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

DECLARE @ManagerUsername NVARCHAR(100) = N'an.tq';
DECLARE @StoreName NVARCHAR(500) = N'%Nhà Văn Hóa Sinh Viên%';

PRINT N'========== 1. KIỂM TRA QUẢN LÝ an.tq ==========';
SELECT
    u.Id AS UserId,
    u.Username,
    u.Role,
    e.Id AS EmployeeId,
    e.EmployeeCode,
    e.FullName AS ManagerName,
    e.PrimaryStoreId,
    ps.Name AS PrimaryStoreName,
    e.IsActive,
    CASE
        WHEN u.Role <> N'Manager' THEN N'❌ Role sai: ' + u.Role
        WHEN e.IsActive = 0 THEN N'❌ QL đang tắt'
        WHEN ps.IsActive = 0 THEN N'❌ Cửa hàng chính đang tắt'
        ELSE N'✓ OK'
    END AS [Status]
FROM dbo.Users u
LEFT JOIN dbo.Employees e ON e.UserId = u.Id
LEFT JOIN dbo.Stores ps ON e.PrimaryStoreId = ps.Id
WHERE u.Username = @ManagerUsername;

DECLARE @ManagerEmployeeId INT;
SELECT @ManagerEmployeeId = e.Id 
FROM dbo.Users u 
LEFT JOIN dbo.Employees e ON e.UserId = u.Id 
WHERE u.Username = @ManagerUsername;

PRINT N'';
PRINT N'========== 2. CỬA HÀNG - MANAGER ASSIGNMENT ==========';
SELECT
    s.Id AS StoreId,
    s.Name AS StoreName,
    s.Address,
    s.ManagerEmployeeId,
    (SELECT e.FullName FROM dbo.Employees e WHERE e.Id = s.ManagerEmployeeId) AS AssignedManagerName,
    CASE
        WHEN s.ManagerEmployeeId IS NULL THEN N'❌ Chưa gán QL'
        WHEN s.ManagerEmployeeId = @ManagerEmployeeId THEN N'✓ Gán cho an.tq'
        ELSE N'⚠️ Gán cho NV khác'
    END AS [ManagerStatus],
    s.IsActive
FROM dbo.Stores s
WHERE s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%';

PRINT N'';
PRINT N'========== 3. LIÊN KẾT NV - CỬA HÀNG (EmployeeStores) ==========';
SELECT
    e.Id AS EmployeeId,
    e.EmployeeCode,
    e.FullName AS EmployeeName,
    e.PrimaryStoreId,
    (SELECT s.Name FROM dbo.Stores s WHERE s.Id = e.PrimaryStoreId) AS PrimaryStoreName,
    es.StoreId AS LinkedStoreId,
    s.Name AS LinkedStoreName,
    es.AssignedAt,
    e.IsActive,
    u.Role,
    CASE
        WHEN e.IsActive = 0 THEN N'❌ NV tắt'
        WHEN u.Role = N'Manager' THEN N'📌 QL'
        WHEN es.StoreId <> e.PrimaryStoreId THEN N'⚠️ Linked nhưng không phải Primary'
        ELSE N'✓ OK'
    END AS [Status]
FROM dbo.EmployeeStores es
LEFT JOIN dbo.Employees e ON es.EmployeeId = e.Id
LEFT JOIN dbo.Users u ON e.UserId = u.Id
LEFT JOIN dbo.Stores s ON es.StoreId = s.Id
WHERE (s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%')
   OR e.FullName IN (N'Cao Thị Diệp Thanh', N'Trần Thị Bích Đào', N'Võ Ngọc Trâm', N'Ngô Hoàng Nam', N'Trần Quốc An')
ORDER BY e.FullName, es.StoreId;

PRINT N'';
PRINT N'========== 4. NGUYÊN NHÂN HỦY CA - Kiểm tra overlap ==========';
PRINT N'Các ca bị HỦY vào 2026-09-06:';
SELECT
    sr.Id,
    sr.WorkDate,
    sr.StartTime,
    sr.EndTime,
    sr.Status,
    e.FullName,
    e.EmployeeCode,
    sr.RejectReason,
    s.Name AS StoreName,
    COALESCE(sr.ReviewedBy, 0) AS ReviewedBy
FROM dbo.ShiftRegistrations sr
LEFT JOIN dbo.Employees e ON sr.EmployeeId = e.Id
LEFT JOIN dbo.Stores s ON sr.StoreId = s.Id
WHERE (s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%')
  AND sr.WorkDate = N'2026-09-06'
  AND sr.Status = N'Cancelled'
ORDER BY e.FullName, sr.StartTime;

PRINT N'';
PRINT N'========== 5. PENDING CHANGES - CHỨ HẠNG/CHƯA ÁP DỤNG ==========';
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
    DATEDIFF(DAY, CAST(GETUTCDATE() AS DATE), pc.ApplyDate) AS DaysUntilApply,
    CASE
        WHEN pc.IsApplied = 1 THEN N'✓ Đã áp dụng'
        WHEN pc.ApplyDate <= CAST(GETUTCDATE() AS DATE) THEN N'⚠️ QUÁ HẠN - cần áp dụng ngay'
        ELSE N'⏳ Chờ ' + CAST(DATEDIFF(DAY, CAST(GETUTCDATE() AS DATE), pc.ApplyDate) AS NVARCHAR(10)) + N' ngày'
    END AS [Status]
FROM dbo.EmployeeStorePendingChanges pc
WHERE pc.EmployeeId = @ManagerEmployeeId
   OR pc.EmployeeId IN (
       SELECT e.Id FROM dbo.Employees e 
       WHERE e.FullName IN (N'Cao Thị Diệp Thanh', N'Trần Thị Bích Đào', N'Võ Ngọc Trâm', N'Ngô Hoàng Nam')
   )
ORDER BY pc.ApplyDate DESC;

IF NOT EXISTS (
    SELECT 1 FROM dbo.EmployeeStorePendingChanges pc
    WHERE pc.EmployeeId = @ManagerEmployeeId
       OR pc.EmployeeId IN (
           SELECT e.Id FROM dbo.Employees e 
           WHERE e.FullName IN (N'Cao Thị Diệp Thanh', N'Trần Thị Bích Đào', N'Võ Ngọc Trâm', N'Ngô Hoàng Nam')
       )
)
BEGIN
    PRINT N'✓ Không có pending changes';
END

PRINT N'';
PRINT N'========== KẾT LUẬN ==========';
PRINT N'Nếu bảng 1: an.tq role khác Manager → QL sai role ❌';
PRINT N'Nếu bảng 2: Cửa hàng chưa gán QL (NULL) → an.tq không thấy ca đăng ký ❌';
PRINT N'Nếu bảng 3: NV không linked hoặc sai Primary Store → NV không được gán đúng ❌';
PRINT N'Nếu bảng 4: Có lý do hủy → ca bị hủy do lý do nào ';
PRINT N'Nếu bảng 5: Có pending changes quá hạn → cần chạy áp dụng ngay ⚠️';

GO
