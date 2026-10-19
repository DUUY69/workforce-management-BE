-- ============================================================
-- TÌM KIẾM: Tìm employee "phong" - lấy code thực tế
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'━━━ TÌM KIẾM Employee "phong" ━━━';
PRINT N'';

-- Tìm employee có chứa từ "phong"
SELECT 
    e.Id,
    e.EmployeeCode AS [Code],
    e.FullName,
    e.IsActive,
    u.Email,
    u.UserName
FROM dbo.Employees e
LEFT JOIN dbo.Users u ON e.UserId = u.Id
WHERE LOWER(e.EmployeeCode) LIKE N'%phong%'
   OR LOWER(e.FullName) LIKE N'%phong%'
ORDER BY e.EmployeeCode;

PRINT N'';
PRINT N'━━━ Tất Cả Employees (để tìm thủ công) ━━━';
PRINT N'';

SELECT TOP 30
    e.Id,
    e.EmployeeCode AS [Code],
    e.FullName,
    e.IsActive
FROM dbo.Employees e
ORDER BY e.EmployeeCode;

PRINT N'';
PRINT N'✅ Nếu tìm thấy employee "phong" ở trên:';
PRINT N'   → Dùng [Code] thực tế để update CHECK_PHONG_DDD_STATUS.sql';
PRINT N'   → Thay "phong.ddd" bằng code thực tế';

GO
