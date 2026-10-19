-- ============================================================
-- KIỂM TRA: Tình trạng phong.ddd - KHÔNG THAY ĐỔI DỮ LIỆU
-- Chỉ SELECT để xem hiện tại
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

PRINT N'╔════════════════════════════════════════════════════════════════╗';
PRINT N'║      KIỂM TRA TÌNH TRẠNG phong.ddd - CHỈ XEM, KHÔNG THAY ĐỔI     ║';
PRINT N'╚════════════════════════════════════════════════════════════════╝';

PRINT N'';
PRINT N'━━━ BƯỚC 1: Tìm Employee phong.ddd ━━━';
PRINT N'';

SELECT
    e.Id,
    e.EmployeeCode,
    e.FullName,
    e.Phone,
    e.IsActive,
    e.CreatedAt
FROM dbo.Employees e
WHERE e.EmployeeCode = N'phong.ddd' 
   OR LOWER(e.EmployeeCode) LIKE N'%phong%ddd%'
   OR LOWER(e.FullName) LIKE N'%phong%ddd%';

-- phong.ddd = Employee ID 36 (Danh Dỏ Duy Phong)
DECLARE @phongId INT = 36;

IF @phongId IS NULL
BEGIN
    PRINT N'';
    PRINT N'⚠️  CẢNH BÁO: Không tìm thấy employee phong.ddd (ID=36)';
    GOTO END_SCRIPT;
END

PRINT N'';
PRINT N'✓ Tìm thấy phong.ddd - Employee ID: ' + CAST(@phongId AS NVARCHAR(10));

PRINT N'';
PRINT N'━━━ BƯỚC 2: Xem Tất Cả Phiếu Lương của phong.ddd ━━━';
PRINT N'';

SELECT
    p.Id AS PayrollId,
    p.Month,
    p.Year,
    p.Status AS PayrollStatus,
    s.Name AS StoreName,
    pd.Id AS DetailId,
    pd.EmployeeConfirmStatus,
    pd.EmployeeConfirmedAt,
    CAST(pd.WorkedHours AS DECIMAL(10,2)) AS Hours,
    CAST(pd.GrossSalary AS DECIMAL(15,0)) AS GrossSalary,
    CAST(pd.GrossSalary + pd.Bonus + pd.DeliveryAllowance - pd.Deduction AS DECIMAL(15,0)) AS NetSalary,
    p.EmployeeConfirmDeadline,
    p.ApprovedAt
FROM dbo.PayrollDetails pd
INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
INNER JOIN dbo.Stores s ON p.StoreId = s.Id
WHERE pd.EmployeeId = @phongId
ORDER BY p.Year DESC, p.Month DESC, p.Status DESC;

PRINT N'';
PRINT N'━━━ BƯỚC 3: Phân Tích Tình Trạng ━━━';
PRINT N'';

-- Đếm theo status
DECLARE @totalPayroll INT = 0;
DECLARE @approvedPaid INT = 0;
DECLARE @pendingCount INT = 0;
DECLARE @noneCount INT = 0;
DECLARE @confirmedCount INT = 0;
DECLARE @autoConfirmedCount INT = 0;
DECLARE @otherCount INT = 0;

SELECT
    @totalPayroll = COUNT(*),
    @approvedPaid = SUM(CASE WHEN p.Status IN (N'Approved', N'Paid') THEN 1 ELSE 0 END),
    @pendingCount = SUM(CASE WHEN pd.EmployeeConfirmStatus = N'Pending' THEN 1 ELSE 0 END),
    @noneCount = SUM(CASE WHEN pd.EmployeeConfirmStatus = N'None' THEN 1 ELSE 0 END),
    @confirmedCount = SUM(CASE WHEN pd.EmployeeConfirmStatus = N'Confirmed' THEN 1 ELSE 0 END),
    @autoConfirmedCount = SUM(CASE WHEN pd.EmployeeConfirmStatus = N'AutoConfirmed' THEN 1 ELSE 0 END),
    @otherCount = SUM(CASE WHEN pd.EmployeeConfirmStatus NOT IN (N'Pending', N'None', N'Confirmed', N'AutoConfirmed') THEN 1 ELSE 0 END)
FROM dbo.PayrollDetails pd
INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
WHERE pd.EmployeeId = @phongId;

PRINT N'📊 THỐNG KÊ:';
PRINT N'   Tổng phiếu lương: ' + CAST(@totalPayroll AS NVARCHAR(10));
PRINT N'   - Đã duyệt (Approved/Paid): ' + CAST(@approvedPaid AS NVARCHAR(10));
PRINT N'   Trạng thái xác nhận:';
PRINT N'   - Pending (chờ xác nhận): ' + CAST(@pendingCount AS NVARCHAR(10)) + N' ✓ Sẽ có button';
PRINT N'   - None (phiếu cũ): ' + CAST(@noneCount AS NVARCHAR(10)) + N' ✓ Sẽ có button';
PRINT N'   - Confirmed (đã xác nhận): ' + CAST(@confirmedCount AS NVARCHAR(10)) + N' ✓ Không cần button';
PRINT N'   - AutoConfirmed (tự xác nhận): ' + CAST(@autoConfirmedCount AS NVARCHAR(10)) + N' ✓ Không cần button';
PRINT N'   - Khác (lỗi dữ liệu?): ' + CAST(@otherCount AS NVARCHAR(10)) + N' ❌ CẦN FIX';

PRINT N'';
PRINT N'━━━ BƯỚC 4: Chi Tiết Phiếu Lương CẦN FIX (nếu có) ━━━';
PRINT N'';

IF @otherCount > 0
BEGIN
    PRINT N'⚠️  Tìm thấy ' + CAST(@otherCount AS NVARCHAR(10)) + N' phiếu CÓ VẤN ĐỀ:';
    PRINT N'';
    
    SELECT
        p.Id AS PayrollId,
        p.Month,
        p.Year,
        p.Status AS PayrollStatus,
        s.Name AS StoreName,
        pd.EmployeeConfirmStatus AS HiệnTạiStatus,
        N'Pending' AS SẽThànhStatus,
        pd.EmployeeConfirmedAt
    FROM dbo.PayrollDetails pd
    INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
    INNER JOIN dbo.Stores s ON p.StoreId = s.Id
    WHERE pd.EmployeeId = @phongId
      AND p.Status IN (N'Approved', N'Paid')
      AND pd.EmployeeConfirmStatus NOT IN (N'Pending', N'None', N'Confirmed', N'AutoConfirmed')
    ORDER BY p.Year DESC, p.Month DESC;
    
    PRINT N'';
    PRINT N'✅ ĐỀ XUẤT: Chạy FIX_PHONG_DDD_SALARY_CONFIRM_BUTTON.sql để reset về "Pending"';
END
ELSE
BEGIN
    PRINT N'✓ Không tìm thấy phiếu lương nào có vấn đề';
    PRINT N'  phong.ddd đã có trạng thái xác nhận hợp lệ';
    PRINT N'  Nếu vẫn không thấy button → kiểm tra logic frontend hoặc BE logic';
END

PRINT N'';
PRINT N'━━━ BƯỚC 5: Kiểm Tra Frontend Logic ━━━';
PRINT N'';
PRINT N'Button "Xác nhận phiếu lương" sẽ hiển thị khi CÀ HAI điều kiện:';
PRINT N'1️⃣  EmployeeConfirmStatus IN ("Pending", "None")';
PRINT N'2️⃣  Payroll.Status IN ("Approved", "Paid")';
PRINT N'';
PRINT N'Phiếu lương của phong.ddd:';

SELECT
    CASE 
        WHEN p.Status IN (N'Approved', N'Paid') THEN N'✓'
        ELSE N'❌'
    END AS 'Điều kiện 2',
    CASE 
        WHEN pd.EmployeeConfirmStatus IN (N'Pending', N'None') THEN N'✓'
        ELSE N'❌'
    END AS 'Điều kiện 1',
    CASE 
        WHEN p.Status IN (N'Approved', N'Paid') AND pd.EmployeeConfirmStatus IN (N'Pending', N'None') 
            THEN N'✅ CÓ BUTTON'
        ELSE N'❌ KHÔNG BUTTON'
    END AS KếtQuả,
    p.Month,
    p.Year,
    p.Status AS PayrollStatus,
    pd.EmployeeConfirmStatus,
    s.Name
FROM dbo.PayrollDetails pd
INNER JOIN dbo.Payrolls p ON pd.PayrollId = p.Id
INNER JOIN dbo.Stores s ON p.StoreId = s.Id
WHERE pd.EmployeeId = @phongId
ORDER BY p.Year DESC, p.Month DESC;

PRINT N'';
PRINT N'━━━ KẾT LUẬN ━━━';
PRINT N'';

IF @otherCount > 0
    PRINT N'🔴 CẦN CHẠY FIX: Có ' + CAST(@otherCount AS NVARCHAR(10)) + N' phiếu lương có EmployeeConfirmStatus không hợp lệ';
ELSE IF @pendingCount + @noneCount > 0
    PRINT N'🟢 KHÔNG CẦN FIX: phong.ddd đã có phiếu lương chờ xác nhận (status = Pending/None)';
ELSE
    PRINT N'🟡 CẦN KIỂM TRA: Tất cả phiếu đều đã xác nhận hoặc không có phiếu nào';

PRINT N'';
END_SCRIPT:
PRINT N'╔════════════════════════════════════════════════════════════════╗';
PRINT N'║           KIỂM TRA HOÀN TẤT - CHƯA THAY ĐỔI DỮ LIỆU             ║';
PRINT N'╚════════════════════════════════════════════════════════════════╝';
GO
