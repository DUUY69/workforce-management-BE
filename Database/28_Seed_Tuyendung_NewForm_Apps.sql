-- Demo hồ sơ form tuyển dụng MỚI (answersJson đầy đủ field tuyendung)
-- Chạy trên DB WorkforceManagement

DECLARE @JobId INT = (SELECT TOP 1 Id FROM dbo.JobPostings WHERE Slug = N'ung-tuyen-chung' OR Status = N'Open' ORDER BY Id);
IF @JobId IS NULL
BEGIN
    INSERT INTO dbo.JobPostings (Title,Slug,Department,Location,Description,Status,PublishedAt,CreatedAt)
    VALUES (N'Đăng ký nhận tin tuyển dụng', N'ung-tuyen-chung', N'F&B', N'TP.HCM', N'<p>Form chung</p>', N'Open', GETUTCDATE(), GETUTCDATE());
    SET @JobId = SCOPE_IDENTITY();
END

DECLARE @Store1 INT = (SELECT TOP 1 Id FROM dbo.Stores WHERE IsActive = 1 ORDER BY Id);
DECLARE @Store2 INT = (SELECT TOP 1 Id FROM dbo.Stores WHERE IsActive = 1 AND Id <> @Store1 ORDER BY Id);
IF @Store2 IS NULL SET @Store2 = @Store1;

-- Xóa demo cũ cùng email (nếu chạy lại)
DELETE FROM dbo.JobApplications
WHERE Email IN (
  N'nguyenvana.tuyendung@example.com',
  N'tranthib.tuyendung@example.com',
  N'leminhc.tuyendung@example.com',
  N'phamthid.demo@example.com'
);

INSERT INTO dbo.JobApplications
(JobPostingId, FullName, DateOfBirth, Gender, Phone, Email, NationalId, Address, EducationLevel, PreferredStoreId, AnswersJson, Status, SubmittedAt)
VALUES
(
  @JobId,
  N'Nguyễn Văn A',
  '2000-05-12', N'Nam', N'0912345678', N'nguyenvana.tuyendung@example.com', N'079200001234',
  N'123 Nguyễn Cơ Thạch, TP. Hồ Chí Minh', N'Cao đẳng', @Store1,
  N'{"fullName":"Nguyễn Văn A","phone":"0912345678","dateOfBirth":"2000-05-12","email":"nguyenvana.tuyendung@example.com","gender":"Nam","nationalId":"079200001234","province":"TP. Hồ Chí Minh","addressDetail":"123 Nguyễn Cơ Thạch, P.An Lợi Đông","educationLevel":"Cao đẳng","currentJob":"Phục vụ quán cafe","desiredPosition":"Pha chế","desiredArea":"Quận 2, Thủ Đức","storeProvince":"TP. Hồ Chí Minh","preferredStoreId":' + CAST(@Store1 AS NVARCHAR(10)) + N',"workShifts":["Ca A (6:30 - 15:00)","Ca linh hoạt ( trên 4 tiếng/1 ca )"],"daysPerWeek":"6 ngày","tetAvailability":"Có thể làm Tết","startDate":"2026-08-01","recruitChannel":"Fanpage","workedBefore":"Chưa"}',
  N'New', GETUTCDATE()
),
(
  @JobId,
  N'Trần Thị B',
  '1998-11-20', N'Nữ', N'0987654321', N'tranthib.tuyendung@example.com', N'079198005678',
  N'45 Lê Văn Thiêm, Hà Nội', N'Đại học', @Store2,
  N'{"fullName":"Trần Thị B","phone":"0987654321","dateOfBirth":"1998-11-20","email":"tranthib.tuyendung@example.com","gender":"Nữ","nationalId":"079198005678","province":"Hà Nội","addressDetail":"45 Lê Văn Thiêm, Thanh Xuân","educationLevel":"Đại học","currentJob":"Thu ngân siêu thị","desiredPosition":"Thu ngân","desiredArea":"Thanh Xuân","storeProvince":"TP. Hồ Chí Minh","preferredStoreId":' + CAST(@Store2 AS NVARCHAR(10)) + N',"workShifts":["Ca B (14:30 - 23:00)"],"daysPerWeek":"5 ngày","tetAvailability":"Không thể làm Tết","startDate":"2026-08-15","recruitChannel":"Tiktok","workedBefore":"Có"}',
  N'Screening', GETUTCDATE()
),
(
  @JobId,
  N'Lê Minh C',
  '1995-03-08', N'Nam', N'0909123456', N'leminhc.tuyendung@example.com', N'079195009999',
  N'88 Đồng Đen, TP.HCM', N'Trung cấp', @Store1,
  N'{"fullName":"Lê Minh C","phone":"0909123456","dateOfBirth":"1995-03-08","email":"leminhc.tuyendung@example.com","gender":"Nam","nationalId":"079195009999","province":"TP. Hồ Chí Minh","addressDetail":"88 Đồng Đen, Tân Bình","educationLevel":"Trung cấp","currentJob":"Bảo vệ","desiredPosition":"Quản lý cửa hàng","desiredArea":"Tân Bình, Phú Nhuận","storeProvince":"TP. Hồ Chí Minh","preferredStoreId":' + CAST(@Store1 AS NVARCHAR(10)) + N',"workShifts":["Ca A (6:30 - 15:00)","Ca B (14:30 - 23:00)"],"daysPerWeek":"7 ngày","tetAvailability":"Có thể làm Tết","startDate":"2026-07-25","recruitChannel":"Tại cửa hàng","workedBefore":"Chưa"}',
  N'New', GETUTCDATE()
);

PRINT N'Da seed 3 ho so form moi.';
SELECT TOP 5 Id, FullName, Email, Status, LEFT(AnswersJson, 80) AS AnswersHead
FROM dbo.JobApplications
ORDER BY Id DESC;
