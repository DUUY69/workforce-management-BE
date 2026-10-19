-- ============================================================
-- TÌM Employee từ User phong.ddd (ID=35)
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'━━━ TÌM Employee của User phong.ddd (ID=35) ━━━';
PRINT N'';

-- User phong.ddd có ID = 35
DECLARE @userId INT = 35;

SELECT 
    u.Id AS UserId,
    u.UserName,
    u.Email,
    u.Role,
    e.Id AS EmployeeId,
    e.EmployeeCode,
    e.FullName,
    e.IsActive
FROM dbo.Users u
LEFT JOIN dbo.Employees e ON e.UserId = u.Id
WHERE u.Id = @userId;

PRINT N'';
PRINT N'━━━ Nếu không tìm thấy Employee ━━━';
PRINT N'Có thể user phong.ddd chưa được link với Employee';
PRINT N'Hoặc Employee đã bị xoá';
PRINT N'';

-- Nếu muốn xem tất cả users không có employee
PRINT N'━━━ Các User không có Employee ━━━';
SELECT 
    u.Id,
    u.UserName,
    u.Email,
    u.Role
FROM dbo.Users u
LEFT JOIN dbo.Employees e ON e.UserId = u.Id
WHERE e.Id IS NULL
ORDER BY u.Id;

GO
