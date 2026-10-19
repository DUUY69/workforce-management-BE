-- ============================================================
-- KIỂM TRA bất đồng bộ: NV169 vs NV170 (cùng tên Thái Thảo Nhi)
--
-- DS Nhân viên đọc: Employees.PrimaryStoreId
-- Dropdown QL Cửa hàng đọc: Stores.ManagerEmployeeId
-- Hai cột KHÁC NHAU → có thể lệch nếu gán sai hoặc sửa một bên.
--
-- Chạy trên SSMS production, database WorkforceManagement.
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'============================================================';
PRINT N'1. HAI BẢN GHI NHÂN VIÊN CÙNG TÊN';
PRINT N'============================================================';

SELECT
    e.Id AS EmployeeId,
    e.EmployeeCode,
    e.FullName,
    e.PrimaryStoreId,
    ps.Name AS PrimaryStoreName,
    u.Id AS UserId,
    u.Username,
    u.Role,
    e.IsActive
FROM dbo.Employees e
LEFT JOIN dbo.Stores ps ON ps.Id = e.PrimaryStoreId
LEFT JOIN dbo.Users u ON u.Id = e.UserId
WHERE e.EmployeeCode IN (N'NV169', N'NV170')
   OR e.FullName LIKE N'%Thái%Nhi%'
   OR e.FullName LIKE N'%Thai%Nhi%'
ORDER BY e.EmployeeCode;

PRINT N'';
PRINT N'============================================================';
PRINT N'2. CH TRƯỜNG SA — ManagerEmployeeId (dropdown Cửa hàng)';
PRINT N'============================================================';

SELECT
    s.Id AS StoreId,
    s.Name,
    s.ManagerEmployeeId,
    m.EmployeeCode AS ManagerCode,
    m.FullName AS ManagerName,
    mu.Username AS ManagerLogin
FROM dbo.Stores s
LEFT JOIN dbo.Employees m ON m.Id = s.ManagerEmployeeId
LEFT JOIN dbo.Users mu ON mu.Id = m.UserId
WHERE s.Name LIKE N'%74%Trường%'
   OR s.Name LIKE N'%Trường Sa%'
ORDER BY s.Id;

PRINT N'';
PRINT N'============================================================';
PRINT N'3. EmployeeStores — NV gán vào CH nào';
PRINT N'============================================================';

SELECT
    e.EmployeeCode,
    e.FullName,
    s.Name AS StoreName,
    es.StoreId
FROM dbo.EmployeeStores es
JOIN dbo.Employees e ON e.Id = es.EmployeeId
JOIN dbo.Stores s ON s.Id = es.StoreId
WHERE e.EmployeeCode IN (N'NV169', N'NV170')
ORDER BY e.EmployeeCode, s.Name;

PRINT N'';
PRINT N'============================================================';
PRINT N'4. TÓM TẮT — chỗ nào lệch?';
PRINT N'============================================================';

SELECT
    N'DS Nhân viên (NV170)' AS Nguon,
    e.EmployeeCode,
    ps.Name AS CuaHang
FROM dbo.Employees e
LEFT JOIN dbo.Stores ps ON ps.Id = e.PrimaryStoreId
WHERE e.EmployeeCode = N'NV170'

UNION ALL

SELECT
    N'Dropdown Cửa hàng (Stores.ManagerEmployeeId)',
    m.EmployeeCode,
    s.Name
FROM dbo.Stores s
JOIN dbo.Employees m ON m.Id = s.ManagerEmployeeId
WHERE s.Name LIKE N'%74%Trường%';

PRINT N'';
PRINT N'>>> Nếu NV170 = Trường Sa nhưng ManagerCode = NV169 → gán QL sai trên trang Cửa hàng.';
PRINT N'>>> Sửa: chọn NV170 (user nhi.tt1) làm QL CH, hoặc chạy script 17_Fix_Manager_Nhi_TruongSa.sql';
GO
