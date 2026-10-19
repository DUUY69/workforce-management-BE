-- ============================================================
-- FIX: Gán an.tq (EmployeeId = 52) làm QL của Deer Coffee
-- Xoá QL cũ (DUY_Test) trước
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'========== TRƯỚC KHI FIX ==========';
SELECT
    s.Id,
    s.Name AS StoreName,
    s.ManagerEmployeeId,
    (SELECT e.FullName FROM dbo.Employees e WHERE e.Id = s.ManagerEmployeeId) AS CurrentManagerName
FROM dbo.Stores s
WHERE s.Id = 16;  -- Deer Coffee - Nhà Văn Hóa Sinh Viên

PRINT N'';
PRINT N'BƯỚC 1: Xoá QL cũ (DUY_Test - EmployeeId = 62) khỏi cửa hàng';

-- Step 1: Xoá QL khỏi DUY_Test
UPDATE dbo.Stores
SET ManagerEmployeeId = NULL,
    UpdatedAt = GETUTCDATE()
WHERE ManagerEmployeeId = 62;

PRINT N'✓ Đã xoá QL khỏi DUY_Test';

PRINT N'';
PRINT N'BƯỚC 2: Gán an.tq (EmployeeId = 52) làm QL của Deer Coffee';

-- Step 2: Gán an.tq cho Deer Coffee
UPDATE dbo.Stores
SET ManagerEmployeeId = 52,
    UpdatedAt = GETUTCDATE()
WHERE Id = 16;  -- Deer Coffee - Nhà Văn Hóa Sinh Viên

PRINT N'✓ Đã gán an.tq làm QL của Deer Coffee';

PRINT N'';
PRINT N'========== SAU KHI FIX ==========';
SELECT
    s.Id,
    s.Name AS StoreName,
    s.ManagerEmployeeId,
    (SELECT e.FullName FROM dbo.Employees e WHERE e.Id = s.ManagerEmployeeId) AS NewManagerName
FROM dbo.Stores s
WHERE s.Id = 16;

PRINT N'';
PRINT N'✅ HOÀN THÀNH! an.tq giờ là QL của cửa hàng Deer Coffee - Nhà Văn Hóa Sinh Viên';
PRINT N'   an.tq sẽ thấy toàn bộ ca đăng ký của NV tại cửa hàng này.';

GO
