-- ============================================================
-- DEBUG: Kiểm tra lịch sử xác nhận & tìm nguyên nhân
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'╔════════════════════════════════════════════════════════════════╗';
PRINT N'║         DEBUG: Tìm Nguyên Nhân Không Thấy Button              ║';
PRINT N'╚════════════════════════════════════════════════════════════════╝';

DECLARE @phongId INT = 36;

PRINT N'';
PRINT N'━━━ 1️⃣  XEM PHIẾU LƯƠNG & LỊCH SỬ XÁC NHẬN ━━━';
PRINT N'';

SELECT
    'PHIẾU CHỜ XÁC NHẬN' AS [Type],
    p.Id AS PayrollId,
    p.Month,
    p.Year,
    p.Status AS PayrollStatus,
    pd.EmployeeConfirmStatus,
    pd.EmployeeConfirmedAt,
    CASE 
        WHEN p.Status IN (N'Approved', N'Paid') AND pd.EmployeeConfirmStatus IN (N'Pending', N'None')
            THEN N'✅ PHẢI CÓ BUTTON'
        ELSE N'❌ KHÔNG CÓ BUTTON'
    END AS ButtonStatus,
    s.Name AS StoreName
FROM dbo.PayrollDetails pd
INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
INNER JOIN dbo.Stores s ON p.StoreId = s.Id
WHERE pd.EmployeeId = @phongId
ORDER BY p.Year DESC, p.Month DESC;

PRINT N'';
PRINT N'━━━ 2️⃣  KIỂM TRA CÓ LỊCH SỬ XÁC NHẬN KHÔNG ━━━';
PRINT N'';

SELECT
    plog.Id,
    plog.PayrollId,
    plog.ChangedBy,
    plog.Action,
    plog.FromStatus,
    plog.ToStatus,
    plog.Message,
    plog.CreatedAt,
    u.Username
FROM dbo.PayrollAuditLogs plog
LEFT JOIN dbo.Users u ON plog.ChangedBy = u.Id
WHERE plog.PayrollId IN (
    SELECT p.Id FROM dbo.PayrollDetails pd
    INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
    WHERE pd.EmployeeId = @phongId
)
ORDER BY plog.CreatedAt DESC;

PRINT N'';
PRINT N'━━━ 3️⃣  KIỂM TRA USER PHONG.DDD ━━━';
PRINT N'';

SELECT
    u.Id,
    u.Username,
    u.Email,
    u.Role,
    u.IsActive,
    u.CreatedAt,
    e.EmployeeCode,
    e.FullName
FROM dbo.Users u
LEFT JOIN dbo.Employees e ON e.UserId = u.Id
WHERE u.Username = N'phong.ddd';

PRINT N'';
PRINT N'━━━ 4️⃣  KIỂM TRA CÓ LỖI GÌ TRONG LOG KHÔNG ━━━';
PRINT N'';

SELECT
    'KIỂM TRA MANUAL' AS Info,
    N'- Xem file: BE/be-dev.log' AS Log_Location,
    N'- Tìm từ: "phong.ddd" hoặc "EmployeeId 36"' AS Search_Keyword,
    N'- Tìm từ: "confirm-mine" hoặc "ConfirmMine"' AS Search_Keyword2,
    N'- Tìm từ: "error" hoặc "exception"' AS Search_Keyword3;

PRINT N'';
PRINT N'━━━ ĐỀ XUẤT KIỂM TRA ━━━';
PRINT N'';

PRINT N'✅ 1. Frontend: Mở F12 (DevTools)';
PRINT N'   - Tab Network → Refresh → Tìm request /payrolls/my';
PRINT N'   - Xem response, EmployeeConfirmStatus là gì?';
PRINT N'   - Có error không?';
PRINT N'';
PRINT N'✅ 2. Console: F12 → Tab Console';
PRINT N'   - Có red error không?';
PRINT N'   - Chạy: localStorage.clear(); location.reload();';
PRINT N'';
PRINT N'✅ 3. Backend: Xem be-dev.log';
PRINT N'   - Tìm: "phong.ddd" và "confirm-mine"';
PRINT N'   - Có lỗi không?';
PRINT N'';
PRINT N'✅ 4. Database: Chạy script này xem có ghi nhận xác nhận không';
PRINT N'   - Nếu EmployeeConfirmedAt NULL → chưa xác nhận';
PRINT N'   - Nếu có giá trị → đã xác nhận rồi';
PRINT N'';

GO
