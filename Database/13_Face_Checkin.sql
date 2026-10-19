-- Tích hợp điểm danh bằng nhận diện khuôn mặt (AI camera theo cửa hàng)
-- Thêm cấu hình camera check-in cho từng cửa hàng + cờ đã đăng ký khuôn mặt cho nhân viên.
USE WorkforceManagement;
GO

-- ── Stores: cấu hình camera check-in ──────────────────────────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Stores') AND name = 'CheckinCameraRtsp')
BEGIN
    ALTER TABLE Stores ADD CheckinCameraRtsp NVARCHAR(500) NULL;
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Stores') AND name = 'CheckinCameraEnabled')
BEGIN
    ALTER TABLE Stores ADD CheckinCameraEnabled BIT NOT NULL
        CONSTRAINT DF_Stores_CheckinCameraEnabled DEFAULT (0);
END
GO

-- ROI dạng "x1,y1,x2,y2" (tùy chọn; NULL = quét toàn khung hình)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Stores') AND name = 'CheckinRoi')
BEGIN
    ALTER TABLE Stores ADD CheckinRoi NVARCHAR(100) NULL;
END
GO

-- ── Employees: trạng thái đăng ký khuôn mặt ───────────────────────────────────
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Employees') AND name = 'FaceRegistered')
BEGIN
    ALTER TABLE Employees ADD FaceRegistered BIT NOT NULL
        CONSTRAINT DF_Employees_FaceRegistered DEFAULT (0);
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Employees') AND name = 'FaceUpdatedAt')
BEGIN
    ALTER TABLE Employees ADD FaceUpdatedAt DATETIME2 NULL;
END
GO

-- ── Attendances: hỗ trợ tự chấm vào/ra bằng nhận diện khuôn mặt ────────────────
-- IsFaceCheckin: phân biệt bản ghi do AI tạo (để job tự chốt ca không đụng chấm tay)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Attendances') AND name = 'IsFaceCheckin')
BEGIN
    ALTER TABLE Attendances ADD IsFaceCheckin BIT NOT NULL
        CONSTRAINT DF_Attendances_IsFaceCheckin DEFAULT (0);
END
GO

-- LastSeenAt: mốc thời gian camera thấy mặt nhân viên gần nhất (dùng để tự chốt check-out)
IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('Attendances') AND name = 'LastSeenAt')
BEGIN
    ALTER TABLE Attendances ADD LastSeenAt DATETIME2 NULL;
END
GO
