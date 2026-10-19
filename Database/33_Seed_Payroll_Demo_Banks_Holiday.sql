-- Demo: chuẩn hóa tên NH + gắn data xác nhận phiếu lương (local/dev).
USE WorkforceManagement;
GO

-- Tên ngân hàng / chủ TK: chữ thường → sẽ chuẩn hoá qua app khi lưu;
-- cập nhật mẫu ACB / Vietcombank phổ biến.
UPDATE e SET
  e.BankName = UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(ISNULL(e.BankName, N'ACB'), N'á', N'A'), N'à', N'A'), N'ả', N'A'), N'ã', N'A'), N'ạ', N'A'), N'đ', N'D')),
  e.BankAccountName = UPPER(e.FullName)
FROM dbo.Employees e
WHERE e.IsActive = 1 AND (e.BankName IS NULL OR e.BankAccountNo IS NULL OR e.BankAccountName IS NULL);

UPDATE e SET
  e.BankName = CASE
    WHEN e.BankName LIKE N'%ACB%' OR e.BankName IS NULL THEN N'ACB'
    WHEN e.BankName LIKE N'%Vietcom%' OR e.BankName LIKE N'%VCB%' THEN N'VIETCOMBANK'
    WHEN e.BankName LIKE N'%Techcom%' OR e.BankName LIKE N'%TCB%' THEN N'TECHCOMBANK'
    ELSE e.BankName
  END,
  e.BankAccountNo = ISNULL(NULLIF(e.BankAccountNo, N''), CONCAT(N'00', e.Id, N'1234567')),
  e.BankAccountName = ISNULL(NULLIF(e.BankAccountName, N''), UPPER(e.FullName))
FROM dbo.Employees e
WHERE e.IsActive = 1;
GO

-- Đảm bảo có ngày lễ trong tháng 7 (mẫu) để ghi chú khi tính lại lương.
IF NOT EXISTS (SELECT 1 FROM dbo.Holidays WHERE [Date] = '2026-07-27')
BEGIN
  INSERT INTO dbo.Holidays ([Date], Name, Multiplier, IsActive)
  VALUES ('2026-07-27', N'Ngày Thương binh Liệt sĩ (mẫu)', 2.0, 1);
END
GO

PRINT '33_Seed_Payroll_Demo_Banks_Holiday applied.';
GO
