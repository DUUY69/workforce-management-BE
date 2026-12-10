-- ============================================================
-- 35_Add_Store_QrSecretKey.sql
-- Thêm cột QrSecretKey cho bảng Stores để phục vụ tạo mã QR động
-- ============================================================

USE WorkforceManagement;
GO

IF COL_LENGTH('dbo.Stores', 'QrSecretKey') IS NULL
BEGIN
    ALTER TABLE dbo.Stores ADD QrSecretKey NVARCHAR(100) NULL;
    PRINT 'Da them cot QrSecretKey vao bang Stores.';
END
ELSE
BEGIN
    PRINT 'Cot QrSecretKey da ton tai.';
END
GO

-- Sinh key mac dinh cho cac cua hang hien co chua co key
UPDATE dbo.Stores
SET QrSecretKey = 'wf_store_' + LOWER(REPLACE(CAST(NEWID() AS NVARCHAR(36)), '-', ''))
WHERE QrSecretKey IS NULL OR QrSecretKey = '';
GO

PRINT 'Da cap nhat QrSecretKey cho tat ca cac cua hang.';
GO
