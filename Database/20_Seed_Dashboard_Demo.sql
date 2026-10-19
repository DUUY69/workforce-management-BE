-- ============================================================
-- SEED DỮ LIỆU MẪU PHONG PHÚ — test Dashboard vận hành
-- Chạy trên DB local WorkforceManagement (SSMS / sqlcmd)
-- An toàn chạy lại: chỉ INSERT khi chưa có (theo tên CH / mã NV)
-- ============================================================
USE WorkforceManagement;
GO
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

DECLARE @adminUserId INT = (SELECT TOP 1 Id FROM dbo.Users WHERE Username = N'admin');
DECLARE @pwd NVARCHAR(500) = (SELECT TOP 1 PasswordHash FROM dbo.Users WHERE Username = N'admin');
DECLARE @today DATE = CAST(GETDATE() AS DATE);

IF @adminUserId IS NULL OR @pwd IS NULL
BEGIN
    RAISERROR(N'Chưa có user admin — chạy 03_SeedData_Real.sql trước.', 16, 1);
    RETURN;
END

PRINT N'=== 1. Backfill Brand/Area cửa hàng cũ ===';
UPDATE dbo.Stores SET Brand = N'Passion Coffee', Area = N'Quận 1', UpdatedAt = GETUTCDATE()
WHERE Name LIKE N'%Q1%' AND (Brand IS NULL OR LTRIM(RTRIM(Brand)) = N'');
UPDATE dbo.Stores SET Brand = N'Passion Coffee', Area = N'Quận 7', UpdatedAt = GETUTCDATE()
WHERE Name LIKE N'%Q7%' AND (Brand IS NULL OR LTRIM(RTRIM(Brand)) = N'');
UPDATE dbo.Stores SET Brand = N'Passion Coffee', Area = N'Bình Thạnh', UpdatedAt = GETUTCDATE()
WHERE Name LIKE N'%Bình Thạnh%' AND (Brand IS NULL OR LTRIM(RTRIM(Brand)) = N'');

PRINT N'=== 2. Thêm cửa hàng mẫu ===';
DECLARE @newStores TABLE (
    Name NVARCHAR(200),
    Address NVARCHAR(500),
    Brand NVARCHAR(100),
    Area NVARCHAR(100),
    RequiredStaff INT,
    MgrUsername NVARCHAR(100),
    MgrCode NVARCHAR(20),
    MgrName NVARCHAR(200)
);

INSERT INTO @newStores VALUES
(N'Passio - 74 Trường Sa', N'74 Trường Sa, Gia Định, Hồ Chí Minh', N'Passio', N'Hồ Chí Minh', 6, N'mgr.truongsa', N'QL004', N'Thái Thảo Nhi'),
(N'Betea - Nhà Văn Hóa Sinh Viên', N'Nhà Văn Hóa Sinh Viên, Dĩ An, Bình Dương', N'Betea', N'Bình Dương', 5, N'mgr.betea', N'QL005', N'Nguyễn Văn Betea'),
(N'Deer - Landmark 81', N'720A Điện Biên Phủ, Bình Thạnh, Hồ Chí Minh', N'Deer', N'Hồ Chí Minh', 7, N'mgr.landmark', N'QL006', N'Trần Thị Landmark'),
(N'Passion Coffee - Thủ Đức', N'Vincom Thủ Đức, Thủ Đức, Hồ Chí Minh', N'Passion Coffee', N'Thủ Đức', 5, N'mgr.thuduc', N'QL007', N'Lê Văn Thủ Đức'),
(N'Passio - Nguyễn Huệ', N'45 Nguyễn Huệ, Quận 1, Hồ Chí Minh', N'Passio', N'Quận 1', 6, N'mgr.nguyenhue', N'QL008', N'Phạm Thị Huệ'),
(N'Betea - Quận 7', N'SC VivoCity, Quận 7, Hồ Chí Minh', N'Betea', N'Quận 7', 5, N'mgr.betea7', N'QL009', N'Hoàng Văn Betea 7'),
(N'Deer - Quận 3', N'Nam Kỳ Khởi Nghĩa, Quận 3, Hồ Chí Minh', N'Deer', N'Quận 3', 6, N'mgr.deer3', N'QL010', N'Võ Thị Deer Q3');

INSERT INTO dbo.Stores (Name, Address, Brand, Area, RequiredStaffPerDay, StandardWorkHoursPerDay, OvertimeRateMultiplier, IsActive, CreatedAt)
SELECT ns.Name, ns.Address, ns.Brand, ns.Area, ns.RequiredStaff, 8, 1.5, 1, GETUTCDATE()
FROM @newStores ns
WHERE NOT EXISTS (SELECT 1 FROM dbo.Stores s WHERE s.Name = ns.Name);

PRINT N'=== 3. Tạo quản lý + gán ManagerEmployeeId ===';
DECLARE @mgr TABLE (Username NVARCHAR(100), EmpCode NVARCHAR(20), FullName NVARCHAR(200), StoreName NVARCHAR(200));
INSERT INTO @mgr
SELECT MgrUsername, MgrCode, MgrName, Name FROM @newStores;

INSERT INTO dbo.Users (Username, Email, PasswordHash, Role, IsActive)
SELECT m.Username, m.Username + N'@demo.vn', @pwd, N'Manager', 1
FROM @mgr m
WHERE NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.Username = m.Username);

INSERT INTO dbo.Employees (UserId, EmployeeCode, FullName, Phone, StartDate, IsActive, PrimaryStoreId)
SELECT u.Id, m.EmpCode, m.FullName, N'0900000000', DATEADD(MONTH, -3, @today), 1, s.Id
FROM @mgr m
JOIN dbo.Users u ON u.Username = m.Username
JOIN dbo.Stores s ON s.Name = m.StoreName
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employees e WHERE e.EmployeeCode = m.EmpCode);

INSERT INTO dbo.EmployeeStores (EmployeeId, StoreId)
SELECT e.Id, s.Id
FROM @mgr m
JOIN dbo.Employees e ON e.EmployeeCode = m.EmpCode
JOIN dbo.Stores s ON s.Name = m.StoreName
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.EmployeeStores es WHERE es.EmployeeId = e.Id AND es.StoreId = s.Id
);

UPDATE s
SET s.ManagerEmployeeId = e.Id, s.UpdatedAt = GETUTCDATE()
FROM dbo.Stores s
JOIN @mgr m ON m.StoreName = s.Name
JOIN dbo.Employees e ON e.EmployeeCode = m.EmpCode;

PRINT N'=== 4. Tạo nhân viên mẫu (4 NV / CH mới) ===';
DECLARE @nvSeed TABLE (
    Username NVARCHAR(100),
    EmpCode NVARCHAR(20),
    FullName NVARCHAR(200),
    StoreName NVARCHAR(200),
    Hourly DECIMAL(18,2)
);

;WITH nums AS (
    SELECT 1 n UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
),
stores AS (SELECT Name FROM @newStores)
INSERT INTO @nvSeed (Username, EmpCode, FullName, StoreName, Hourly)
SELECT
    LOWER(REPLACE(REPLACE(s.Name, N' ', N''), N'-', N'')) + N'.nv' + CAST(n.n AS NVARCHAR(10)),
    N'NV' + RIGHT(N'00' + CAST(20 + ROW_NUMBER() OVER (ORDER BY s.Name, n.n) AS NVARCHAR(10)), 3),
    CASE n.n
        WHEN 1 THEN N'Nguyễn Văn ' + LEFT(s.Name, 8)
        WHEN 2 THEN N'Trần Thị ' + LEFT(s.Name, 8)
        WHEN 3 THEN N'Lê Văn ' + LEFT(s.Name, 8)
        ELSE N'Phạm Thị ' + LEFT(s.Name, 8)
    END,
    s.Name,
    30000 + (n.n * 500) + (ROW_NUMBER() OVER (ORDER BY s.Name) * 200)
FROM stores s
CROSS JOIN nums n;

INSERT INTO dbo.Users (Username, Email, PasswordHash, Role, IsActive)
SELECT v.Username, v.Username + N'@demo.vn', @pwd, N'Employee', 1
FROM @nvSeed v
WHERE NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.Username = v.Username);

INSERT INTO dbo.Employees (UserId, EmployeeCode, FullName, Phone, StartDate, IsActive, PrimaryStoreId)
SELECT u.Id, v.EmpCode, v.FullName, N'0911000000', DATEADD(MONTH, -2, @today), 1, s.Id
FROM @nvSeed v
JOIN dbo.Users u ON u.Username = v.Username
JOIN dbo.Stores s ON s.Name = v.StoreName
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employees e WHERE e.EmployeeCode = v.EmpCode);

INSERT INTO dbo.EmployeeStores (EmployeeId, StoreId)
SELECT e.Id, s.Id
FROM @nvSeed v
JOIN dbo.Employees e ON e.EmployeeCode = v.EmpCode
JOIN dbo.Stores s ON s.Name = v.StoreName
WHERE NOT EXISTS (SELECT 1 FROM dbo.EmployeeStores es WHERE es.EmployeeId = e.Id AND es.StoreId = s.Id);

INSERT INTO dbo.SalaryCoefficients (EmployeeId, BaseSalaryPerHour, Coefficient, EffectiveFrom, Note, CreatedBy, CreatedAt, SalaryType)
SELECT e.Id, v.Hourly, 1.0, DATEFROMPARTS(YEAR(@today), MONTH(@today), 1), N'Seed dashboard demo', @adminUserId, GETUTCDATE(), N'Hourly'
FROM @nvSeed v
JOIN dbo.Employees e ON e.EmployeeCode = v.EmpCode
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.SalaryCoefficients sc
    WHERE sc.EmployeeId = e.Id AND sc.EffectiveFrom = DATEFROMPARTS(YEAR(@today), MONTH(@today), 1)
);

-- Bổ sung NV cho 3 CH cũ (mỗi CH thêm 2 NV)
DECLARE @oldNv TABLE (Username NVARCHAR(100), EmpCode NVARCHAR(20), FullName NVARCHAR(200), StoreId INT, Hourly DECIMAL(18,2));
INSERT INTO @oldNv VALUES
(N'nv.q1a', N'NV049', N'Đỗ Văn Q1 A', 1, 32000),
(N'nv.q1b', N'NV050', N'Huỳnh Thị Q1 B', 1, 33000),
(N'nv.q7a', N'NV051', N'Nguyễn Văn Q7 A', 2, 34000),
(N'nv.q7b', N'NV052', N'Lý Thị Q7 B', 2, 35000),
(N'nv.bta', N'NV053', N'Vũ Văn BT A', 3, 36000),
(N'nv.btb', N'NV054', N'Đinh Thị BT B', 3, 37000);

INSERT INTO dbo.Users (Username, Email, PasswordHash, Role, IsActive)
SELECT o.Username, o.Username + N'@demo.vn', @pwd, N'Employee', 1
FROM @oldNv o WHERE NOT EXISTS (SELECT 1 FROM dbo.Users u WHERE u.Username = o.Username);

INSERT INTO dbo.Employees (UserId, EmployeeCode, FullName, Phone, StartDate, IsActive, PrimaryStoreId)
SELECT u.Id, o.EmpCode, o.FullName, N'0922000000', DATEADD(MONTH, -1, @today), 1, o.StoreId
FROM @oldNv o
JOIN dbo.Users u ON u.Username = o.Username
WHERE NOT EXISTS (SELECT 1 FROM dbo.Employees e WHERE e.EmployeeCode = o.EmpCode);

INSERT INTO dbo.EmployeeStores (EmployeeId, StoreId)
SELECT e.Id, o.StoreId FROM @oldNv o JOIN dbo.Employees e ON e.EmployeeCode = o.EmpCode
WHERE NOT EXISTS (SELECT 1 FROM dbo.EmployeeStores es WHERE es.EmployeeId = e.Id AND es.StoreId = o.StoreId);

INSERT INTO dbo.SalaryCoefficients (EmployeeId, BaseSalaryPerHour, Coefficient, EffectiveFrom, Note, CreatedBy, CreatedAt, SalaryType)
SELECT e.Id, o.Hourly, 1.0, DATEFROMPARTS(YEAR(@today), MONTH(@today), 1), N'Seed dashboard demo', @adminUserId, GETUTCDATE(), N'Hourly'
FROM @oldNv o JOIN dbo.Employees e ON e.EmployeeCode = o.EmpCode
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.SalaryCoefficients sc WHERE sc.EmployeeId = e.Id
      AND sc.EffectiveFrom = DATEFROMPARTS(YEAR(@today), MONTH(@today), 1)
);

PRINT N'=== 5. Đăng ký ca Approved — 7 ngày gần nhất ===';
DECLARE @d INT = 0;
WHILE @d <= 6
BEGIN
    DECLARE @work DATE = DATEADD(DAY, -@d, @today);

    ;WITH empStore AS (
        SELECT es.EmployeeId, es.StoreId,
               ROW_NUMBER() OVER (PARTITION BY es.StoreId ORDER BY es.EmployeeId) AS rn
        FROM dbo.EmployeeStores es
        JOIN dbo.Employees e ON e.Id = es.EmployeeId
        JOIN dbo.Users u ON u.Id = e.UserId
        WHERE u.Role = N'Employee' AND e.IsActive = 1
    )
    INSERT INTO dbo.ShiftRegistrations (EmployeeId, ShiftId, StartTime, EndTime, StoreId, WorkDate, Status, ReviewedBy, ReviewedAt, CreatedAt)
    SELECT es.EmployeeId, NULL, st.StartTime, st.EndTime, es.StoreId, @work, N'Approved', @adminUserId, GETUTCDATE(), GETUTCDATE()
    FROM empStore es
    CROSS APPLY (VALUES
        (CAST('07:00:00' AS TIME), CAST('12:00:00' AS TIME)),
        (CAST('12:00:00' AS TIME), CAST('17:00:00' AS TIME))
    ) st(StartTime, EndTime)
    WHERE es.rn <= 4
      AND ((es.StoreId + es.EmployeeId + @d + DATEPART(WEEKDAY, @work)) % 5) <> 0
      AND NOT EXISTS (
          SELECT 1 FROM dbo.ShiftRegistrations r
          WHERE r.EmployeeId = es.EmployeeId AND r.StoreId = es.StoreId AND r.WorkDate = @work
            AND r.StartTime = st.StartTime AND r.EndTime = st.EndTime
      );

    SET @d += 1;
END

PRINT N'=== 6. Chấm công 6 ngày trước (Confirmed) ===';
;WITH regs AS (
    SELECT r.Id, r.EmployeeId, r.StoreId, r.WorkDate, r.StartTime, r.EndTime,
           ROW_NUMBER() OVER (PARTITION BY r.WorkDate, r.StoreId ORDER BY r.Id) AS seq
    FROM dbo.ShiftRegistrations r
    WHERE r.Status = N'Approved' AND r.WorkDate < @today AND r.WorkDate >= DATEADD(DAY, -6, @today)
)
INSERT INTO dbo.Attendances (
    EmployeeId, StoreId, WorkDate, CheckIn, CheckOut, OvertimeHours, Status, Note,
    CreatedBy, CreatedAt, ShiftRegistrationId, ActualCheckIn, ActualCheckOut, ReviewStatus, EditCount, FlaggedForReview, IsFaceCheckin
)
SELECT
    x.EmployeeId, x.StoreId, x.WorkDate,
    x.CheckIn, x.CheckOut, x.OT, x.Status, N'Seed demo',
    @adminUserId, GETUTCDATE(), x.Id,
    x.ActualIn, x.ActualOut, N'Confirmed', 0, 0, 0
FROM (
    SELECT
        r.Id, r.EmployeeId, r.StoreId, r.WorkDate,
        r.StartTime AS CheckIn,
        r.EndTime AS CheckOut,
        CASE WHEN (r.seq % 7) = 0 THEN 1.0 ELSE 0 END AS OT,
        CASE WHEN (r.seq % 11) = 0 THEN N'Absent' ELSE N'Worked' END AS Status,
        CASE WHEN (r.seq % 11) = 0 THEN NULL ELSE DATEADD(MINUTE, CASE WHEN (r.seq % 5) = 0 THEN 12 ELSE 0 END, CAST(r.StartTime AS DATETIME2)) END AS ActualIn,
        CASE WHEN (r.seq % 11) = 0 THEN NULL ELSE CAST(r.EndTime AS DATETIME2) END AS ActualOut
    FROM regs r
) x
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.Attendances a
    WHERE a.EmployeeId = x.EmployeeId AND a.StoreId = x.StoreId AND a.WorkDate = x.WorkDate
);

PRINT N'=== 7. Chấm công HÔM NAY (đa trạng thái cho dashboard) ===';
;WITH todayRegs AS (
    SELECT r.*, ROW_NUMBER() OVER (PARTITION BY r.StoreId ORDER BY r.Id) AS seq
    FROM dbo.ShiftRegistrations r
    WHERE r.WorkDate = @today AND r.Status = N'Approved'
)
INSERT INTO dbo.Attendances (
    EmployeeId, StoreId, WorkDate, CheckIn, CheckOut, OvertimeHours, Status, Note,
    CreatedBy, CreatedAt, ShiftRegistrationId, ActualCheckIn, ActualCheckOut, ReviewStatus, EditCount, FlaggedForReview, IsFaceCheckin
)
SELECT
    t.EmployeeId, t.StoreId, t.WorkDate,
    t.StartTime,
    CASE WHEN (t.seq % 4) = 2 THEN NULL ELSE t.EndTime END,
    CASE WHEN (t.seq % 6) = 0 THEN 1.5 ELSE 0 END,
    CASE WHEN (t.seq % 9) = 0 THEN N'Absent' ELSE N'Worked' END,
    N'Seed today demo',
    @adminUserId, GETUTCDATE(), t.Id,
    CASE
        WHEN (t.seq % 9) = 0 THEN NULL
        WHEN (t.seq % 4) = 3 THEN NULL
        WHEN (t.seq % 5) = 0 THEN DATEADD(MINUTE, 18, CAST(t.StartTime AS DATETIME2))
        ELSE DATEADD(MINUTE, 2, CAST(t.StartTime AS DATETIME2))
    END,
    CASE
        WHEN (t.seq % 9) = 0 THEN NULL
        WHEN (t.seq % 4) = 2 THEN NULL
        ELSE CAST(t.EndTime AS DATETIME2)
    END,
    CASE
        WHEN (t.seq % 9) = 0 THEN N'Confirmed'
        WHEN (t.seq % 4) = 2 THEN N'Open'
        WHEN (t.seq % 7) = 0 THEN N'PendingReview'
        ELSE N'Confirmed'
    END,
    0,
    CASE WHEN (t.seq % 13) = 0 THEN 1 ELSE 0 END,
    CASE WHEN (t.seq % 3) = 0 THEN 1 ELSE 0 END
FROM todayRegs t
WHERE (t.seq % 6) <> 5
  AND NOT EXISTS (
      SELECT 1 FROM dbo.Attendances a
      WHERE a.EmployeeId = t.EmployeeId AND a.StoreId = t.StoreId AND a.WorkDate = t.WorkDate
  );

PRINT N'=== 8. Tóm tắt sau seed ===';
SELECT N'Stores' AS Item, COUNT(*) AS Total FROM dbo.Stores WHERE IsActive = 1
UNION ALL SELECT N'Employees', COUNT(*) FROM dbo.Employees WHERE IsActive = 1
UNION ALL SELECT N'ShiftRegistrations (7 ngày)', COUNT(*) FROM dbo.ShiftRegistrations WHERE WorkDate >= DATEADD(DAY, -6, @today)
UNION ALL SELECT N'Attendances (7 ngày)', COUNT(*) FROM dbo.Attendances WHERE WorkDate >= DATEADD(DAY, -6, @today);

PRINT N'';
PRINT N'=== Xong. Chạy POST /api/setup/reset-demo-passwords để reset mật khẩu demo. ===';
PRINT N'  Admin: admin / Admin@123';
PRINT N'  Manager mới: mgr.truongsa / Manager@123';
PRINT N'  NV mới: <username> / Employee@123';
GO
