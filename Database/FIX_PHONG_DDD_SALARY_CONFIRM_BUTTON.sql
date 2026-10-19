-- ============================================================
-- FIX: phong.ddd không có nút xác nhận lương
-- ⚠️  CHỈ CHẠY NẾUCHECK_PHONG_DDD_STATUS.sql XÁC NHẬN CẦN FIX
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'╔════════════════════════════════════════════════════════════════╗';
PRINT N'║          FIX: phong.ddd - Reset EmployeeConfirmStatus         ║';
PRINT N'╚════════════════════════════════════════════════════════════════╝';

PRINT N'';
PRINT N'TUYỆT ĐỐI: Chạy CHECK_PHONG_DDD_STATUS.sql trước để xác nhận!';
PRINT N'';

PRINT N'━━━ TRƯỚC KHI FIX ━━━';
PRINT N'';

-- phong.ddd = Employee ID 36 (Danh Dỏ Duy Phong)
DECLARE @phongId INT = 36;

IF @phongId IS NULL
BEGIN
    PRINT N'❌ LỖI: Không tìm thấy phong.ddd (ID=36)';
    GOTO END_SCRIPT;
END

PRINT N'✓ Tìm thấy phong.ddd (ID: ' + CAST(@phongId AS NVARCHAR(10)) + N')';
PRINT N'';

-- Hiển thị phiếu cần fix
SELECT
    N'TRƯỚC' AS 'Phase',
    p.Id,
    p.Month,
    p.Year,
    p.Status,
    pd.EmployeeConfirmStatus AS HiệnTại,
    N'(sẽ thành Pending)' AS Ghi_Chú
FROM dbo.PayrollDetails pd
INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
WHERE pd.EmployeeId = @phongId
  AND p.Status IN (N'Approved', N'Paid')
  AND pd.EmployeeConfirmStatus NOT IN (N'Pending', N'None', N'Confirmed', N'AutoConfirmed')
ORDER BY p.Year DESC, p.Month DESC;

DECLARE @needFixCount INT;
SELECT @needFixCount = COUNT(*)
FROM dbo.PayrollDetails pd
INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
WHERE pd.EmployeeId = @phongId
  AND p.Status IN (N'Approved', N'Paid')
  AND pd.EmployeeConfirmStatus NOT IN (N'Pending', N'None', N'Confirmed', N'AutoConfirmed');

IF @needFixCount = 0
BEGIN
    PRINT N'';
    PRINT N'⚠️  Không có phiếu lương nào cần fix';
    PRINT N'    phong.ddd đã có trạng thái xác nhận hợp lệ';
    GOTO END_SCRIPT;
END

PRINT N'';
PRINT N'━━━ THỰC HIỆN FIX ━━━';
PRINT N'';
PRINT N'Sẽ cập nhật ' + CAST(@needFixCount AS NVARCHAR(10)) + N' phiếu lương...';
PRINT N'';

BEGIN TRANSACTION;

UPDATE dbo.PayrollDetails
SET
    EmployeeConfirmStatus = N'Pending',
    EmployeeConfirmedAt = NULL
WHERE
    EmployeeId = @phongId
    AND EmployeeConfirmStatus NOT IN (N'Pending', N'None', N'Confirmed', N'AutoConfirmed')
    AND PayrollId IN (
        SELECT p.Id
        FROM dbo.Payrolls p
        WHERE p.Status IN (N'Approved', N'Paid')
    );

DECLARE @updatedCount INT = @@ROWCOUNT;

PRINT N'✓ Đã cập nhật ' + CAST(@updatedCount AS NVARCHAR(10)) + N' dòng lương';

PRINT N'';
PRINT N'━━━ SAU KHI FIX ━━━';
PRINT N'';

SELECT
    N'SAU' AS 'Phase',
    p.Id,
    p.Month,
    p.Year,
    p.Status,
    pd.EmployeeConfirmStatus AS MớiStatus
FROM dbo.PayrollDetails pd
INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
WHERE pd.EmployeeId = @phongId
ORDER BY p.Year DESC, p.Month DESC;

COMMIT TRANSACTION;

PRINT N'';
PRINT N'━━━ KẾT QUẢ ━━━';
PRINT N'';
PRINT N'✅ FIX THÀNH CÔNG!';
PRINT N'';
PRINT N'Cách kiểm tra:';
PRINT N'1️⃣  Đóng browser phong.ddd hoàn toàn (Clear cache)';
PRINT N'2️⃣  Đăng nhập lại phong.ddd';
PRINT N'3️⃣  Vào Quản Lý Lương → sẽ thấy nút "Xác nhận phiếu lương"';
PRINT N'';

END_SCRIPT:
PRINT N'╔════════════════════════════════════════════════════════════════╗';
PRINT N'║                    FIX HOÀN TẤT                                 ║';
PRINT N'╚════════════════════════════════════════════════════════════════╝';
GO
