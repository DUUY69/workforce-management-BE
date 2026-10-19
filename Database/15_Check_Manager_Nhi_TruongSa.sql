-- ============================================================
-- KIỂM TRA tài khoản Quản lý: nhi.tt1 @ Passio - 74 Trường Sa
--
-- Vì sao QL không thấy nhân viên / đăng ký ca?
--   Hệ thống chỉ cho QL xem cửa hàng có Stores.ManagerEmployeeId = Employee.Id của họ.
--   Nếu thiếu bước gán QL cho CH → danh sách rỗng.
--
-- Chạy trên SSMS, database WorkforceManagement:
--   sqlcmd -S <server> -d WorkforceManagement -i 15_Check_Manager_Nhi_TruongSa.sql
-- ============================================================

USE WorkforceManagement;
GO

SET NOCOUNT ON;

DECLARE @Username   NVARCHAR(100) = N'nhi.tt1';
DECLARE @StoreLike  NVARCHAR(200) = N'%Trường Sa%';   -- đổi nếu tên CH khác
DECLARE @StoreLike2 NVARCHAR(200) = N'%74%';          -- bổ sung tìm CH

PRINT N'============================================================';
PRINT N'1. TÀI KHOẢN USER';
PRINT N'============================================================';

SELECT
    u.Id           AS UserId,
    u.Username,
    u.Email,
    u.Role,
    u.IsActive,
    CASE
        WHEN u.Role <> N'Manager' THEN N'❌ Role phải là Manager'
        WHEN u.IsActive = 0     THEN N'❌ Tài khoản đang tắt'
        ELSE N'✓ OK'
    END AS GhiChu
FROM dbo.Users u
WHERE u.Username = @Username
   OR u.Email LIKE @Username + N'%';

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Username = @Username)
BEGIN
    PRINT N'';
    PRINT N'!!! Không tìm thấy user ''' + @Username + N''' — cần tạo tài khoản trước.';
END

PRINT N'';
PRINT N'============================================================';
PRINT N'2. NHÂN VIÊN (Employee) GẮN VỚI USER';
PRINT N'============================================================';

SELECT
    e.Id             AS EmployeeId,
    e.EmployeeCode,
    e.FullName,
    e.PrimaryStoreId,
    ps.Name          AS PrimaryStoreName,
    e.IsActive       AS EmployeeActive,
    u.Username,
    u.Role,
    CASE
        WHEN e.Id IS NULL           THEN N'❌ User chưa có bản ghi Employees → QL không có employeeId trong token'
        WHEN e.IsActive = 0         THEN N'❌ Nhân viên đang tắt'
        WHEN u.Role <> N'Manager'   THEN N'❌ User không phải Manager'
        ELSE N'✓ OK'
    END AS GhiChu
FROM dbo.Users u
LEFT JOIN dbo.Employees e ON e.UserId = u.Id
LEFT JOIN dbo.Stores ps ON ps.Id = e.PrimaryStoreId
WHERE u.Username = @Username;

PRINT N'';
PRINT N'============================================================';
PRINT N'3. CỬA HÀNG Passio / Trường Sa';
PRINT N'============================================================';

SELECT
    s.Id,
    s.Name,
    s.Address,
    s.IsActive,
    s.ManagerEmployeeId,
    m.FullName       AS ManagerName,
    m.EmployeeCode   AS ManagerCode,
    mu.Username      AS ManagerUsername,
    CASE
        WHEN s.ManagerEmployeeId IS NULL     THEN N'❌ CHƯA GÁN QUẢN LÝ (ManagerEmployeeId = NULL) → QL sẽ không thấy gì'
        WHEN mu.Username <> @Username        THEN N'⚠ Đang gán QL khác: ' + ISNULL(mu.Username, N'?')
        WHEN mu.Username = @Username       THEN N'✓ Đúng QL: ' + @Username
        ELSE N'?'
    END AS GhiChu
FROM dbo.Stores s
LEFT JOIN dbo.Employees m  ON m.Id = s.ManagerEmployeeId
LEFT JOIN dbo.Users mu     ON mu.Id = m.UserId
WHERE s.Name LIKE N'%Passio%'
   OR s.Name LIKE @StoreLike
   OR s.Name LIKE @StoreLike2
   OR s.Address LIKE @StoreLike
ORDER BY s.Name;

PRINT N'';
PRINT N'============================================================';
PRINT N'4. EmployeeStores — QL có được gán vào CH không?';
PRINT N'============================================================';

SELECT
    es.Id,
    e.EmployeeCode,
    e.FullName,
    s.Name           AS StoreName,
    u.Username,
    u.Role,
    CASE
        WHEN u.Username = @Username AND u.Role = N'Manager' THEN N'✓ QL được gán vào CH'
        ELSE N'—'
    END AS GhiChu
FROM dbo.EmployeeStores es
JOIN dbo.Employees e ON e.Id = es.EmployeeId
JOIN dbo.Stores s    ON s.Id = es.StoreId
JOIN dbo.Users u     ON u.Id = e.UserId
WHERE u.Username = @Username
   OR s.Name LIKE N'%Passio%'
   OR s.Name LIKE @StoreLike
ORDER BY s.Name, e.FullName;

PRINT N'';
PRINT N'============================================================';
PRINT N'5. CỬA HÀNG mà ' + @Username + N' được phép quản lý (theo logic BE)';
PRINT N'============================================================';

SELECT
    s.Id,
    s.Name,
    s.ManagerEmployeeId,
    m.FullName AS ManagerName,
  mu.Username AS ManagerUsername
FROM dbo.Stores s
JOIN dbo.Employees m  ON m.Id = s.ManagerEmployeeId
JOIN dbo.Users mu     ON mu.Id = m.UserId
WHERE mu.Username = @Username
  AND s.IsActive = 1;

DECLARE @ManagedCount INT = (
    SELECT COUNT(*)
    FROM dbo.Stores s
    JOIN dbo.Employees m ON m.Id = s.ManagerEmployeeId
    JOIN dbo.Users mu    ON mu.Id = m.UserId
    WHERE mu.Username = @Username AND s.IsActive = 1
);

IF @ManagedCount = 0
    PRINT N'>>> KẾT LUẬN: QL không quản lý CH nào → mọi trang NV / đăng ký ca sẽ TRỐNG.';

PRINT N'';
PRINT N'============================================================';
PRINT N'6. NHÂN VIÊN tại CH Trường Sa (QL sẽ thấy nếu gán đúng)';
PRINT N'============================================================';

SELECT
    e.Id,
    e.EmployeeCode,
    e.FullName,
    s.Name AS StoreName,
    e.IsActive,
    u.Username,
    u.Role
FROM dbo.EmployeeStores es
JOIN dbo.Employees e ON e.Id = es.EmployeeId
JOIN dbo.Stores s    ON s.Id = es.StoreId
LEFT JOIN dbo.Users u ON u.Id = e.UserId
WHERE s.Name LIKE @StoreLike
   OR s.Name LIKE N'%Passio%Trường%'
   OR s.Name LIKE N'%74%Trường%'
ORDER BY e.FullName;

PRINT N'';
PRINT N'============================================================';
PRINT N'7. ĐĂNG KÝ CA gần đây tại CH Trường Sa';
PRINT N'============================================================';

SELECT TOP 50
    r.Id,
    r.WorkDate,
    CONVERT(varchar(5), r.StartTime, 108) + N'–' + CONVERT(varchar(5), r.EndTime, 108) AS KhungGio,
    r.Status,
    e.EmployeeCode,
    e.FullName,
    s.Name AS StoreName
FROM dbo.ShiftRegistrations r
JOIN dbo.Employees e ON e.Id = r.EmployeeId
JOIN dbo.Stores s    ON s.Id = r.StoreId
WHERE s.Name LIKE @StoreLike
   OR s.Name LIKE N'%Passio%Trường%'
   OR s.Name LIKE N'%74%Trường%'
ORDER BY r.WorkDate DESC, r.StartTime;

PRINT N'';
PRINT N'============================================================';
PRINT N'8. TÓM TẮT CHẨN ĐOÁN';
PRINT N'============================================================';

DECLARE @EmpId INT = (
    SELECT e.Id FROM dbo.Users u
    JOIN dbo.Employees e ON e.UserId = u.Id
    WHERE u.Username = @Username
);
DECLARE @StoreId INT = (
    SELECT TOP 1 s.Id FROM dbo.Stores s
    WHERE s.Name LIKE @StoreLike OR s.Name LIKE N'%74%Trường%'
    ORDER BY CASE WHEN s.Name LIKE N'%74%Trường%' THEN 0 ELSE 1 END, s.Id
);
DECLARE @MgrOnStore INT = (
    SELECT s.ManagerEmployeeId FROM dbo.Stores s WHERE s.Id = @StoreId
);

SELECT
    @Username                    AS Username,
    @EmpId                       AS EmployeeId_QL,
    @StoreId                     AS StoreId_TruongSa,
    @MgrOnStore                  AS ManagerEmployeeId_TrenCH,
    CASE WHEN @EmpId IS NULL THEN N'THIẾU' ELSE N'CÓ' END AS CoBanGhiEmployee,
    CASE WHEN @StoreId IS NULL THEN N'KHÔNG TÌM THẤY CH' ELSE N'CÓ' END AS CoCuaHang,
    CASE
        WHEN @EmpId IS NULL                          THEN N'❌ Tạo Employee + Role Manager cho user'
        WHEN @StoreId IS NULL                        THEN N'❌ Kiểm tra tên cửa hàng trong DB'
        WHEN @MgrOnStore IS NULL                     THEN N'❌ Gán ManagerEmployeeId trên Stores (xem mục 9 bên dưới)'
        WHEN @MgrOnStore <> @EmpId                   THEN N'❌ CH đang gán QL khác — cần đổi sang EmployeeId ' + CAST(@EmpId AS nvarchar(20))
        ELSE N'✓ Cấu hình đúng — nếu vẫn trống: đăng xuất/đăng nhập lại để refresh token'
    END AS HuongXuLy;

PRINT N'';
PRINT N'============================================================';
PRINT N'9. (TÙY CHỌN) SỬA — bỏ comment khi đã xem PREVIEW OK';
PRINT N'============================================================';
PRINT N'-- Gán ' + @Username + N' làm QL CH Trường Sa + thêm EmployeeStores';
PRINT N'';

/*
BEGIN TRAN;

DECLARE @u NVARCHAR(100) = N'nhi.tt1';
DECLARE @empId INT = (
    SELECT e.Id FROM dbo.Users u JOIN dbo.Employees e ON e.UserId = u.Id WHERE u.Username = @u
);
DECLARE @storeId INT = (
    SELECT TOP 1 s.Id FROM dbo.Stores s
    WHERE s.Name LIKE N'%Trường Sa%' OR s.Name LIKE N'%74%Trường%'
    ORDER BY s.Id
);

IF @empId IS NULL OR @storeId IS NULL
BEGIN
    PRINT N'Không tìm thấy employee hoặc store — không sửa.';
    ROLLBACK TRAN;
END
ELSE
BEGIN
  -- Đảm bảo role Manager
  UPDATE dbo.Users SET Role = N'Manager', IsActive = 1 WHERE Username = @u;

  -- Gán QL cho CH (bỏ QL cũ ở CH khác nếu cùng người)
  UPDATE dbo.Stores SET ManagerEmployeeId = NULL
  WHERE ManagerEmployeeId = @empId AND Id <> @storeId;

  UPDATE dbo.Stores
  SET ManagerEmployeeId = @empId, UpdatedAt = GETUTCDATE()
  WHERE Id = @storeId;

  -- Gán EmployeeStores nếu chưa có
  IF NOT EXISTS (SELECT 1 FROM dbo.EmployeeStores WHERE EmployeeId = @empId AND StoreId = @storeId)
    INSERT INTO dbo.EmployeeStores (EmployeeId, StoreId, AssignedAt)
    VALUES (@empId, @storeId, GETUTCDATE());

  UPDATE dbo.Employees SET PrimaryStoreId = @storeId WHERE Id = @empId;

  PRINT N'Đã gán QL EmployeeId=' + CAST(@empId AS nvarchar(20)) + N' cho StoreId=' + CAST(@storeId AS nvarchar(20));
  -- COMMIT;
  -- ROLLBACK;
END
*/

PRINT N'';
PRINT N'=== Xong. Nếu mục 8 báo ❌ → chạy mục 9 (bỏ comment) rồi NV đăng xuất/đăng nhập lại. ===';
GO
