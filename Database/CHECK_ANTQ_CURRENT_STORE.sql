-- ============================================================
-- KIỂM TRA: an.tq (EmployeeId = 52) đang quản lý cửa hàng nào?
-- ============================================================

USE WorkforceManagement;
GO

PRINT N'========== CỬA HÀNG HIỆN TẠI DO an.tq QUẢN LÝ ==========';
SELECT
    s.Id,
    s.Name,
    s.Address,
    s.ManagerEmployeeId,
    e.FullName AS ManagerName,
    s.IsActive
FROM dbo.Stores s
LEFT JOIN dbo.Employees e ON s.ManagerEmployeeId = e.Id
WHERE s.ManagerEmployeeId = 52;

PRINT N'';
PRINT N'========== DANH SÁCH TẤT CẢ CỬA HÀNG + QL HIỆN TẠI ==========';
SELECT
    s.Id,
    s.Name,
    s.ManagerEmployeeId,
    (SELECT e.FullName FROM dbo.Employees e WHERE e.Id = s.ManagerEmployeeId) AS ManagerName,
    s.IsActive
FROM dbo.Stores s
ORDER BY s.Name;

GO
