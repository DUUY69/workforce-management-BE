-- DỮ LIỆU TEST: bật camera CH1 + tạo ca hôm nay cho KoroKoro (NV018) và tesst (NV017)
-- Chạy lại nhiều lần an toàn (có chống trùng).
USE WorkforceManagement;
GO

DECLARE @today date = CAST(GETDATE() AS date);
DECLARE @rev int = 2; -- user dùng làm người duyệt (đã có sẵn)

-- 1) Bật camera check-in cho cửa hàng 1 (dùng webcam USB local của AI)
UPDATE Stores
SET CheckinCameraEnabled = 1,
    CheckinCameraRtsp = CASE
        WHEN CheckinCameraRtsp IS NULL OR CheckinCameraRtsp = '' THEN 'webcam://0'
        ELSE CheckinCameraRtsp END
WHERE Id = 1;

-- 2) Ca hôm nay (08:00–22:00, Approved) cho EmployeeId 20 (KoroKoro) và 19 (tesst) tại CH1
INSERT INTO ShiftRegistrations (EmployeeId, ShiftId, StartTime, EndTime, StoreId, WorkDate, Status, ReviewedBy, ReviewedAt, CreatedAt)
SELECT v.EmployeeId, NULL, '08:00:00', '22:00:00', 1, @today, 'Approved', @rev, SYSDATETIME(), SYSDATETIME()
FROM (VALUES (20), (19)) AS v(EmployeeId)
WHERE NOT EXISTS (
    SELECT 1 FROM ShiftRegistrations s
    WHERE s.EmployeeId = v.EmployeeId AND s.StoreId = 1 AND s.WorkDate = @today
      AND s.StartTime = '08:00:00' AND s.EndTime = '22:00:00');
GO

-- Kết quả
SELECT Id, Name, CheckinCameraEnabled, CheckinCameraRtsp FROM Stores WHERE Id = 1;
SELECT Id, EmployeeId, StoreId, WorkDate, StartTime, EndTime, Status
FROM ShiftRegistrations
WHERE WorkDate = CAST(GETDATE() AS date) AND StoreId = 1
ORDER BY EmployeeId;
GO
