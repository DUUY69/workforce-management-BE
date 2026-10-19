-- ============================================================
-- KIỂM TRA: Cửa hàng có NV nào ĐĂNG KÝ CA bị chặn / dễ lỗi không?
--
-- Các nguyên nhân thường gặp:
--   (A) Trùng CH khác — NV đã có ca Pending/Approved ở CH khác cùng ngày + trùng giờ
--   (B) Khung giờ cũ bị hủy/từ chối — đăng ký lại đúng khung → lỗi 500 (BE cũ, chưa deploy fix)
--   (C) Trùng khung đang mở — đã có Pending/Approved đúng khung tại CH này
--   (D) NV không có tài khoản / tài khoản tắt
--
-- Chạy SSMS / sqlcmd trên WorkforceManagement:
--   sqlcmd -S <server> -d WorkforceManagement -i 16_Check_Store_ShiftRegistration_Issues.sql
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

-- ── ĐỔI THAM SỐ TẠI ĐÂY ─────────────────────────────────────
DECLARE @StoreLike   NVARCHAR(200) = N'%Trường Sa%';
DECLARE @StoreLike2  NVARCHAR(200) = N'%74%Trường%';
DECLARE @DateFrom    DATE = CAST(GETDATE() AS DATE);          -- từ hôm nay
DECLARE @DateTo      DATE = DATEADD(DAY, 14, CAST(GETDATE() AS DATE)); -- 14 ngày tới
DECLARE @EmpCodeLike NVARCHAR(50)  = NULL;  -- vd N'NV%' hoặc NULL = tất cả NV tại CH
-- ───────────────────────────────────────────────────────────

DECLARE @StoreId INT = (
    SELECT TOP 1 s.Id
    FROM dbo.Stores s
    WHERE (s.Name LIKE @StoreLike OR s.Name LIKE @StoreLike2 OR s.Address LIKE @StoreLike)
      AND s.IsActive = 1
    ORDER BY CASE WHEN s.Name LIKE N'%74%' THEN 0 ELSE 1 END, s.Id
);

IF @StoreId IS NULL
BEGIN
    PRINT N'!!! Không tìm thấy cửa hàng khớp: ' + @StoreLike;
    RETURN;
END

DECLARE @StoreName NVARCHAR(200) = (SELECT Name FROM dbo.Stores WHERE Id = @StoreId);

PRINT N'============================================================';
PRINT N'CỬA HÀNG: ' + @StoreName + N' (Id=' + CAST(@StoreId AS nvarchar(20)) + N')';
PRINT N'Khoảng ngày: ' + CONVERT(nvarchar(10), @DateFrom, 103) + N' → ' + CONVERT(nvarchar(10), @DateTo, 103);
PRINT N'============================================================';

-- ── 1. Danh sách NV thuộc CH ────────────────────────────────
PRINT N'';
PRINT N'--- 1. Nhân viên thuộc cửa hàng ---';

SELECT
    e.Id,
    e.EmployeeCode,
    e.FullName,
    e.IsActive AS NV_Active,
    u.Username,
    u.Role,
    u.IsActive AS TK_Active,
    CASE
        WHEN u.Id IS NULL           THEN N'⚠ Chưa có tài khoản đăng nhập'
        WHEN u.IsActive = 0         THEN N'❌ Tài khoản tắt — không đăng ký ca được'
        WHEN u.Role <> N'Employee'  THEN N'— (không phải NV)'
        WHEN e.IsActive = 0         THEN N'❌ NV đang tắt'
        ELSE N'✓ OK'
    END AS GhiChu
FROM dbo.EmployeeStores es
JOIN dbo.Employees e ON e.Id = es.EmployeeId
LEFT JOIN dbo.Users u ON u.Id = e.UserId
WHERE es.StoreId = @StoreId
  AND (@EmpCodeLike IS NULL OR e.EmployeeCode LIKE @EmpCodeLike OR e.FullName LIKE @EmpCodeLike)
ORDER BY e.FullName;

-- ── 2. Ca đã đăng ký tại CH (Pending/Approved) ──────────────
PRINT N'';
PRINT N'--- 2. Ca đang chờ / đã duyệt tại CH (trong khoảng ngày) ---';

SELECT
    r.WorkDate,
    CONVERT(varchar(5), r.StartTime, 108) + N'–' + CONVERT(varchar(5), r.EndTime, 108) AS KhungGio,
    r.Status,
    e.EmployeeCode,
    e.FullName,
    r.Id AS RegId
FROM dbo.ShiftRegistrations r
JOIN dbo.Employees e ON e.Id = r.EmployeeId
WHERE r.StoreId = @StoreId
  AND r.WorkDate BETWEEN @DateFrom AND @DateTo
  AND r.Status IN (N'Pending', N'Approved')
ORDER BY r.WorkDate, r.StartTime, e.FullName;

-- ── 3. (A) TRÙNG CH KHÁC — chặn đăng ký tại CH này ─────────
PRINT N'';
PRINT N'--- 3. ❌ NV tại CH này nhưng đã có ca ở CH KHÁC (cùng ngày, trùng giờ) ---';
PRINT N'    → App báo: "Trùng khung giờ với ca tại [CH khác]..." — phải hủy ca nhầm trước';

SELECT
    e.EmployeeCode,
    e.FullName,
    rHere.WorkDate,
    CONVERT(varchar(5), rHere.StartTime, 108) + N'–' + CONVERT(varchar(5), rHere.EndTime, 108) AS MuonDK_TaiCHNay,
    sOther.Name AS CH_Khac,
    CONVERT(varchar(5), rOther.StartTime, 108) + N'–' + CONVERT(varchar(5), rOther.EndTime, 108) AS CaDangCo,
    rOther.Status AS TrangThaiCaKhac,
    rOther.Id AS RegId_CaKhac
FROM dbo.EmployeeStores es
JOIN dbo.Employees e ON e.Id = es.EmployeeId
JOIN dbo.ShiftRegistrations rOther ON rOther.EmployeeId = e.Id
JOIN dbo.Stores sOther ON sOther.Id = rOther.StoreId
CROSS APPLY (
    -- Khung giờ NV có thể đang cố đăng ký tại CH này (ca đã có tại CH khác)
    SELECT rOther.WorkDate AS WorkDate, rOther.StartTime AS StartTime, rOther.EndTime AS EndTime
) rHere
WHERE es.StoreId = @StoreId
  AND rOther.StoreId <> @StoreId
  AND rOther.WorkDate BETWEEN @DateFrom AND @DateTo
  AND rOther.Status IN (N'Pending', N'Approved')
  AND (@EmpCodeLike IS NULL OR e.EmployeeCode LIKE @EmpCodeLike OR e.FullName LIKE @EmpCodeLike)
ORDER BY rOther.WorkDate, e.FullName, sOther.Name;

-- ── 4. (B) KHUNG CŨ ĐÃ HỦY — dễ lỗi 500 khi đăng ký lại (BE cũ) ─
PRINT N'';
PRINT N'--- 4. ⚠ NV có ca Cancelled/Rejected đúng khung — đăng ký lại có thể LỖI 500 (nếu BE chưa deploy fix) ---';

SELECT
    e.EmployeeCode,
    e.FullName,
    r.WorkDate,
    CONVERT(varchar(5), r.StartTime, 108) + N'–' + CONVERT(varchar(5), r.EndTime, 108) AS KhungGio,
    r.Status,
    r.RejectReason,
    r.Id AS RegId,
    N'Đăng ký lại đúng khung này → cần BE mới (reuse row) hoặc xóa/hủy đã xử lý' AS GhiChu
FROM dbo.ShiftRegistrations r
JOIN dbo.Employees e ON e.Id = r.EmployeeId
WHERE r.StoreId = @StoreId
  AND r.WorkDate BETWEEN @DateFrom AND @DateTo
  AND r.Status IN (N'Cancelled', N'Rejected')
  AND NOT EXISTS (
      SELECT 1 FROM dbo.ShiftRegistrations x
      WHERE x.EmployeeId = r.EmployeeId AND x.StoreId = r.StoreId
        AND x.WorkDate = r.WorkDate AND x.StartTime = r.StartTime AND x.EndTime = r.EndTime
        AND x.Status IN (N'Pending', N'Approved')
  )
  AND (@EmpCodeLike IS NULL OR e.EmployeeCode LIKE @EmpCodeLike OR e.FullName LIKE @EmpCodeLike)
ORDER BY r.WorkDate, e.FullName;

-- ── 5. (C) Đã có ca mở đúng khung tại CH — không cần đăng ký lại ─
PRINT N'';
PRINT N'--- 5. ✓ NV đã có ca Pending/Approved tại CH (không cần đăng ký trùng) ---';

SELECT
    e.EmployeeCode,
    e.FullName,
    r.WorkDate,
    CONVERT(varchar(5), r.StartTime, 108) + N'–' + CONVERT(varchar(5), r.EndTime, 108) AS KhungGio,
    r.Status,
    r.Id
FROM dbo.ShiftRegistrations r
JOIN dbo.Employees e ON e.Id = r.EmployeeId
WHERE r.StoreId = @StoreId
  AND r.WorkDate BETWEEN @DateFrom AND @DateTo
  AND r.Status IN (N'Pending', N'Approved')
  AND (@EmpCodeLike IS NULL OR e.EmployeeCode LIKE @EmpCodeLike OR e.FullName LIKE @EmpCodeLike)
ORDER BY r.WorkDate, e.FullName;

-- ── 6. TÓM TẮT: NV có vấn đề đăng ký ───────────────────────
PRINT N'';
PRINT N'--- 6. TÓM TẮT — NV cần xử lý ---';

;WITH StoreEmps AS (
    SELECT e.Id AS EmployeeId, e.EmployeeCode, e.FullName, u.Username, u.IsActive AS UserActive, e.IsActive AS EmpActive
    FROM dbo.EmployeeStores es
    JOIN dbo.Employees e ON e.Id = es.EmployeeId
    LEFT JOIN dbo.Users u ON u.Id = e.UserId
    WHERE es.StoreId = @StoreId
      AND (@EmpCodeLike IS NULL OR e.EmployeeCode LIKE @EmpCodeLike OR e.FullName LIKE @EmpCodeLike)
),
CrossStore AS (
    SELECT DISTINCT se.EmployeeId, N'Trùng ca CH khác' AS VanDe,
           CONVERT(nvarchar(10), ro.WorkDate, 103) + N' ' + CONVERT(varchar(5), ro.StartTime, 108) + N'–' + CONVERT(varchar(5), ro.EndTime, 108) + N' @ ' + so.Name AS ChiTiet
    FROM StoreEmps se
    JOIN dbo.ShiftRegistrations ro ON ro.EmployeeId = se.EmployeeId
    JOIN dbo.Stores so ON so.Id = ro.StoreId
    WHERE ro.StoreId <> @StoreId
      AND ro.WorkDate BETWEEN @DateFrom AND @DateTo
      AND ro.Status IN (N'Pending', N'Approved')
),
GhostSlot AS (
    SELECT DISTINCT se.EmployeeId, N'Ca cũ Cancelled/Rejected (dễ lỗi 500)' AS VanDe,
           CONVERT(nvarchar(10), r.WorkDate, 103) + N' ' + CONVERT(varchar(5), r.StartTime, 108) + N'–' + CONVERT(varchar(5), r.EndTime, 108) AS ChiTiet
    FROM StoreEmps se
    JOIN dbo.ShiftRegistrations r ON r.EmployeeId = se.EmployeeId AND r.StoreId = @StoreId
    WHERE r.WorkDate BETWEEN @DateFrom AND @DateTo
      AND r.Status IN (N'Cancelled', N'Rejected')
),
NoAccount AS (
    SELECT se.EmployeeId, N'Không có TK / TK tắt' AS VanDe, ISNULL(se.Username, N'(chưa có user)') AS ChiTiet
    FROM StoreEmps se
    WHERE se.Username IS NULL OR se.UserActive = 0 OR se.EmpActive = 0
),
AllIssues AS (
    SELECT * FROM CrossStore
    UNION ALL SELECT * FROM GhostSlot
    UNION ALL SELECT * FROM NoAccount
)
SELECT
    se.EmployeeCode,
    se.FullName,
    se.Username,
    ai.VanDe,
    ai.ChiTiet
FROM StoreEmps se
JOIN AllIssues ai ON ai.EmployeeId = se.EmployeeId
ORDER BY se.FullName, ai.VanDe, ai.ChiTiet;

IF @@ROWCOUNT = 0
    PRINT N'>>> Không phát hiện NV bị chặn đăng ký trong khoảng ngày (hoặc chưa có dữ liệu ca).';

-- ── 7. Tìm 1 NV cụ thể (vd đăng ký nhầm) ───────────────────
PRINT N'';
PRINT N'--- 7. (Tùy chọn) Tất cả ca của 1 NV theo mã/tên ---';
PRINT N'    Đổi @OneEmp bên dưới rồi chạy lại đoạn này nếu cần';

DECLARE @OneEmp NVARCHAR(100) = N'%Ngan%';  -- đổi tên/mã NV cần tra

SELECT
    r.WorkDate,
    CONVERT(varchar(5), r.StartTime, 108) + N'–' + CONVERT(varchar(5), r.EndTime, 108) AS KhungGio,
    r.Status,
    s.Name AS CuaHang,
    r.RejectReason,
    r.Id
FROM dbo.ShiftRegistrations r
JOIN dbo.Employees e ON e.Id = r.EmployeeId
JOIN dbo.Stores s ON s.Id = r.StoreId
WHERE (e.FullName LIKE @OneEmp OR e.EmployeeCode LIKE @OneEmp OR EXISTS (
    SELECT 1 FROM dbo.Users u WHERE u.Id = e.UserId AND u.Username LIKE @OneEmp
))
  AND r.WorkDate >= DATEADD(DAY, -3, CAST(GETDATE() AS DATE))
ORDER BY r.WorkDate, r.StartTime, s.Name;

PRINT N'';
PRINT N'=== Xong. Mục 3 = đăng ký nhầm CH khác. Mục 4 = lỗi 500 khi đăng ký lại. Deploy BE mới + hủy ca nhầm. ===';
GO
