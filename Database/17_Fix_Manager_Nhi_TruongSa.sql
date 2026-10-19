-- ============================================================
-- SỬA DB: Gán QL nhi.tt1 cho Passio - 74 Trường Sa
--
-- Triệu chứng: QL đăng nhập bình thường nhưng không thấy NV / đăng ký ca,
-- popup "Chọn cửa hàng..." — các QL khác OK vì đã có Stores.ManagerEmployeeId.
--
-- Chạy trên SSMS (production), database WorkforceManagement:
--   sqlcmd -S <server> -d WorkforceManagement -i 17_Fix_Manager_Nhi_TruongSa.sql
-- Sau khi chạy: nhi.tt1 đăng xuất → đăng nhập lại.
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

DECLARE @Username NVARCHAR(100) = N'nhi.tt1';

PRINT N'============================================================';
PRINT N'PREVIEW — trước khi sửa';
PRINT N'============================================================';

SELECT
    u.Username,
    u.Role,
    e.Id AS EmployeeId,
    e.EmployeeCode,
    e.FullName,
    e.PrimaryStoreId
FROM dbo.Users u
LEFT JOIN dbo.Employees e ON e.UserId = u.Id
WHERE u.Username = @Username;

SELECT
    s.Id AS StoreId,
    s.Name,
    s.ManagerEmployeeId,
    m.FullName AS CurrentManagerName,
    mu.Username AS CurrentManagerUsername
FROM dbo.Stores s
LEFT JOIN dbo.Employees m ON m.Id = s.ManagerEmployeeId
LEFT JOIN dbo.Users mu ON mu.Id = m.UserId
WHERE s.Name LIKE N'%Trường Sa%'
   OR s.Name LIKE N'%74%Trường%'
   OR (s.Name LIKE N'%Passio%' AND s.Address LIKE N'%Trường Sa%')
ORDER BY s.Id;

DECLARE @empId INT = (
    SELECT e.Id
    FROM dbo.Users u
    JOIN dbo.Employees e ON e.UserId = u.Id
    WHERE u.Username = @Username
);

DECLARE @storeId INT = (
    SELECT TOP 1 s.Id
    FROM dbo.Stores s
    WHERE s.IsActive = 1
      AND (
          s.Name LIKE N'%74%Trường%'
          OR s.Name LIKE N'%Trường Sa%'
          OR (s.Name LIKE N'%Passio%' AND (s.Address LIKE N'%74%' OR s.Address LIKE N'%Trường Sa%'))
      )
    ORDER BY
        CASE WHEN s.Name LIKE N'%74%Trường%' THEN 0 ELSE 1 END,
        s.Id
);

IF @empId IS NULL
BEGIN
    RAISERROR(N'Không tìm thấy Employee cho user %s — tạo nhân viên trước.', 16, 1, @Username);
    RETURN;
END

IF @storeId IS NULL
BEGIN
    RAISERROR(N'Không tìm thấy cửa hàng Trường Sa — kiểm tra tên CH trong dbo.Stores.', 16, 1);
    RETURN;
END

PRINT N'';
PRINT N'Sẽ gán EmployeeId=' + CAST(@empId AS NVARCHAR(20))
    + N' làm QL cho StoreId=' + CAST(@storeId AS NVARCHAR(20));
PRINT N'';

BEGIN TRAN;

-- Role Manager + bật tài khoản
UPDATE dbo.Users
SET Role = N'Manager', IsActive = 1, UpdatedAt = GETUTCDATE()
WHERE Username = @Username;

-- Một QL chỉ quản 1 CH: bỏ gán QL cũ ở CH khác (nếu cùng người)
UPDATE dbo.Stores
SET ManagerEmployeeId = NULL, UpdatedAt = GETUTCDATE()
WHERE ManagerEmployeeId = @empId AND Id <> @storeId;

-- Gán QL cho CH Trường Sa
UPDATE dbo.Stores
SET ManagerEmployeeId = @empId, UpdatedAt = GETUTCDATE()
WHERE Id = @storeId;

-- EmployeeStores (QL cần thấy NV tại CH)
IF NOT EXISTS (
    SELECT 1 FROM dbo.EmployeeStores
    WHERE EmployeeId = @empId AND StoreId = @storeId
)
    INSERT INTO dbo.EmployeeStores (EmployeeId, StoreId, AssignedAt)
    VALUES (@empId, @storeId, GETUTCDATE());

-- CH chính của QL
UPDATE dbo.Employees
SET PrimaryStoreId = @storeId, IsActive = 1, UpdatedAt = GETUTCDATE()
WHERE Id = @empId;

COMMIT TRAN;

PRINT N'============================================================';
PRINT N'ĐÃ SỬA — kiểm tra lại';
PRINT N'============================================================';

SELECT
    s.Id AS StoreId,
    s.Name,
    s.ManagerEmployeeId,
    m.FullName AS ManagerName,
    mu.Username AS ManagerUsername,
    CASE WHEN mu.Username = @Username THEN N'✓ OK' ELSE N'❌' END AS KetQua
FROM dbo.Stores s
JOIN dbo.Employees m ON m.Id = s.ManagerEmployeeId
JOIN dbo.Users mu ON mu.Id = m.UserId
WHERE s.Id = @storeId;

SELECT COUNT(*) AS SoNhanVienTaiCH
FROM dbo.EmployeeStores es
WHERE es.StoreId = @storeId;

PRINT N'';
PRINT N'=== Xong. Yêu cầu ' + @Username + N' đăng xuất và đăng nhập lại. ===';
GO
