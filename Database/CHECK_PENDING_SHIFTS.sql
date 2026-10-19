-- ============================================================
-- KIỂM TRA: CA ĐĂNG KÝ CHƯA DUYỆT (STATUS = PENDING)
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'========== CA ĐĂNG KÝ CHƯA DUYỆT (STATUS = PENDING) ==========';
SELECT
    sr.Id,
    sr.WorkDate,
    sr.StartTime,
    sr.EndTime,
    sr.Status,
    e.FullName AS EmployeeName,
    e.EmployeeCode,
    s.Name AS StoreName,
    sr.CreatedAt,
    sr.ReviewedBy,
    sr.ReviewedAt,
    DATEDIFF(DAY, sr.CreatedAt, GETUTCDATE()) AS DaysPending
FROM dbo.ShiftRegistrations sr
LEFT JOIN dbo.Employees e ON sr.EmployeeId = e.Id
LEFT JOIN dbo.Stores s ON sr.StoreId = s.Id
WHERE sr.Status = 'Pending'
ORDER BY sr.CreatedAt DESC;

PRINT N'';
PRINT N'========== TỔNG CỘNG ==========';
SELECT 
    COUNT(*) AS TotalPending
FROM dbo.ShiftRegistrations 
WHERE Status = 'Pending';

GO
