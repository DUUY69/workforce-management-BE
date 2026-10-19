-- ============================================================
-- KIỂM TRA TÀI KHOẢN: an.tq @ Deer Coffee - Nhà Văn Hóa Sinh Viên
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

DECLARE @Username NVARCHAR(100) = N'an.tq';
DECLARE @StoreName NVARCHAR(500) = N'%Nhà Văn Hóa Sinh Viên%';

PRINT N'========== 1. TÀI KHOẢN USER ==========';
SELECT
    u.Id           AS UserId,
    u.Username,
    u.Email,
    u.Role,
    u.IsActive,
    CASE
        WHEN u.Role <> N'Manager' THEN N'❌ Role phải là Manager'
        WHEN u.IsActive = 0     THEN N'❌ Tài khoản đang tắt'
        ELSE N'✓ OK'
    END AS [Status]
FROM dbo.Users u
WHERE u.Username = @Username;

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Username = @Username)
BEGIN
    PRINT N'❌ KHÔNG TÌM THẤY USER ''' + @Username + N''' — cần tạo tài khoản trước.';
END

PRINT N'';
PRINT N'========== 2. NHÂN VIÊN (Employee) LIÊN KẾT ==========';
SELECT
    e.Id             AS EmployeeId,
    e.EmployeeCode,
    e.FullName,
    e.PrimaryStoreId,
    ps.Name          AS PrimaryStoreName,
    e.IsActive       AS EmployeeActive,
    u.Username,
    u.Role,
    CASE
        WHEN e.IsActive = 0     THEN N'❌ NV đang tắt'
        WHEN u.Role <> N'Manager' THEN N'❌ Role phải là Manager'
        ELSE N'✓ OK'
    END AS [Status]
FROM dbo.Employees e
LEFT JOIN dbo.Users u ON e.UserId = u.Id
LEFT JOIN dbo.Stores ps ON e.PrimaryStoreId = ps.Id
WHERE u.Username = @Username;

PRINT N'';
PRINT N'========== 3. CỬA HÀNG: DEER COFFEE - NHÀ VĂN HÓA SINH VIÊN ==========';
SELECT
    s.Id,
    s.Name,
    s.Address,
    s.ManagerEmployeeId,
    CASE WHEN s.ManagerEmployeeId IS NULL 
         THEN N'❌ Chưa gán QL' 
         ELSE N'✓ Đã gán QL'
    END AS [ManagerStatus],
    (SELECT e.FullName 
     FROM dbo.Employees e 
     WHERE e.Id = s.ManagerEmployeeId) AS ManagerName,
    s.IsActive
FROM dbo.Stores s
WHERE s.Name LIKE @StoreName
   OR s.Name LIKE N'%Deer Coffee%';

PRINT N'';
PRINT N'========== 4. ĐĂNG KÝ CA TẠI CỬA HÀNG NÀY ==========';
SELECT TOP 20
    sr.Id,
    sr.WorkDate,
    sr.StartTime,
    sr.EndTime,
    sr.Status,
    e.FullName AS EmployeeName,
    s.Name AS StoreName
FROM dbo.ShiftRegistrations sr
LEFT JOIN dbo.Employees e ON sr.EmployeeId = e.Id
LEFT JOIN dbo.Stores s ON sr.StoreId = s.Id
WHERE s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%'
ORDER BY sr.WorkDate DESC;

PRINT N'';
PRINT N'========== 5. LIÊN KẾT NHÂN VIÊN - CỬA HÀNG ==========';
SELECT
    e.EmployeeCode,
    e.FullName,
    es.StoreId,
    s.Name AS StoreName,
    es.AssignedAt
FROM dbo.EmployeeStores es
LEFT JOIN dbo.Employees e ON es.EmployeeId = e.Id
LEFT JOIN dbo.Stores s ON es.StoreId = s.Id
WHERE s.Name LIKE @StoreName OR s.Name LIKE N'%Deer Coffee%'
ORDER BY e.FullName;

PRINT N'';
PRINT N'========== KẾT LUẬN ==========';
PRINT N'Nếu bảng 3 cột ManagerEmployeeId = NULL → QL chưa được gán cho cửa hàng này (LỖI)';
PRINT N'Nếu bảng 4 trống → Không có NV nào đăng ký ca (kiểm tra xem có phải vì lỗi gán không)';
PRINT N'Nếu bảng 5 trống → NV chưa được liên kết với cửa hàng (LỖI)';
GO
