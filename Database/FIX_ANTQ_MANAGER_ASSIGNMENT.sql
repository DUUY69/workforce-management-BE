-- ============================================================
-- FIX: Gán an.tq làm QL của cửa hàng Deer Coffee
-- ============================================================

USE WorkforceManagement;
GO

-- Cấu hình
DECLARE @StoreName NVARCHAR(500) = N'%Nhà Văn Hóa Sinh Viên%';
DECLARE @ManagerUsername NVARCHAR(100) = N'an.tq';

-- Lấy EmployeeId của an.tq
DECLARE @ManagerEmployeeId INT;
SELECT @ManagerEmployeeId = e.Id 
FROM dbo.Users u 
LEFT JOIN dbo.Employees e ON e.UserId = u.Id 
WHERE u.Username = @ManagerUsername;

PRINT N'========== TRƯỚC KHI FIX ==========';
SELECT
    s.Id,
    s.Name AS StoreName,
    s.ManagerEmployeeId,
    (SELECT e.FullName FROM dbo.Employees e WHERE e.Id = s.ManagerEmployeeId) AS CurrentManagerName,
    N'QL hiện tại' AS Status
FROM dbo.Stores s
WHERE s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%';

PRINT N'';
PRINT N'Sẽ gán QL mới: ' + @ManagerUsername + N' (EmployeeId = ' + CAST(@ManagerEmployeeId AS NVARCHAR(10)) + N')';

-- FIX: Cập nhật ManagerEmployeeId
UPDATE dbo.Stores
SET ManagerEmployeeId = @ManagerEmployeeId,
    UpdatedAt = GETUTCDATE()
WHERE Name LIKE @StoreName OR Name LIKE N'%Deer Coffee%';

PRINT N'';
PRINT N'========== SAU KHI FIX ==========';
SELECT
    s.Id,
    s.Name AS StoreName,
    s.ManagerEmployeeId,
    (SELECT e.FullName FROM dbo.Employees e WHERE e.Id = s.ManagerEmployeeId) AS NewManagerName,
    N'✓ QL mới' AS Status
FROM dbo.Stores s
WHERE s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%';

PRINT N'';
PRINT N'✅ HOÀN THÀNH! an.tq giờ sẽ thấy toàn bộ ca đăng ký của cửa hàng này.';
GO
