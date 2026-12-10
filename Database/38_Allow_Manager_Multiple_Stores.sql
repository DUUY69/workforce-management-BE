-- SQL Server. Dien dung ten DB staging/production ben duoi; chon cung DB trong SSMS.
-- Dung app cu truoc khi chay, sau do cap nhat WorkforceManagement.Api.dll.
-- Index can khoa schema trong luc tao: chay trong cua so bao tri; thoi gian tuy so cua hang.
-- Khong thay doi phan cong, EmployeeStores, PrimaryStoreId hoac du lieu cham cong/luong.
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET ARITHABORT ON;
SET NUMERIC_ROUNDABORT OFF;
SET XACT_ABORT ON;
SET LOCK_TIMEOUT 15000;

DECLARE @ExpectedDatabase sysname = NULL; -- Vi du: N'TenDatabaseDaXacMinh'
IF @ExpectedDatabase IS NULL OR DB_NAME() <> @ExpectedDatabase OR DB_ID() <= 4
    THROW 51000, 'Dien @ExpectedDatabase va chay tren dung DB ung dung.', 1;

DECLARE @StoreObjectId int = OBJECT_ID(N'dbo.Stores', N'U');
DECLARE @ManagerColumnId int = COLUMNPROPERTY(@StoreObjectId, N'ManagerEmployeeId', 'ColumnId');
IF @StoreObjectId IS NULL OR @ManagerColumnId IS NULL
    THROW 51001, 'DB thieu dbo.Stores.ManagerEmployeeId. Kiem tra schema truoc khi chay.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    -- Chi bo uniqueness tren rieng ManagerEmployeeId; khong dong vao index nhieu cot.
    DECLARE @UniqueIndexes TABLE (IndexId int, IndexName sysname, IsConstraint bit, IndexType tinyint);
    INSERT INTO @UniqueIndexes
    SELECT i.index_id, i.name, i.is_unique_constraint, i.type
    FROM sys.indexes i
    WHERE i.object_id = @StoreObjectId AND i.is_unique = 1
      AND EXISTS (SELECT 1 FROM sys.index_columns ic
                  WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                    AND ic.key_ordinal = 1 AND ic.column_id = @ManagerColumnId)
      AND 1 = (SELECT COUNT(*) FROM sys.index_columns ic
               WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0);

    IF EXISTS (SELECT 1 FROM @UniqueIndexes WHERE IndexType <> 2)
        THROW 51002, 'Unique index ManagerEmployeeId khong phai nonclustered; can xem lai schema.', 1;
    IF EXISTS (SELECT 1 FROM sys.foreign_keys fk JOIN @UniqueIndexes ui
               ON fk.referenced_object_id = @StoreObjectId AND fk.key_index_id = ui.IndexId)
        THROW 51003, 'Co FK phu thuoc unique index ManagerEmployeeId; can xem lai schema.', 1;

    -- Bao ve ten index chuan neu DB da dung ten nay cho cau truc khac.
    IF EXISTS (SELECT 1 FROM sys.indexes i
               WHERE i.object_id = @StoreObjectId AND i.name = N'IX_Stores_ManagerEmployeeId'
                 AND (i.type <> 2 OR i.is_unique_constraint = 1 OR
                      1 <> (SELECT COUNT(*) FROM sys.index_columns ic
                            WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0) OR
                      NOT EXISTS (SELECT 1 FROM sys.index_columns ic
                                  WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                                    AND ic.key_ordinal = 1 AND ic.column_id = @ManagerColumnId)))
        THROW 51004, 'Ten IX_Stores_ManagerEmployeeId da duoc dung cho index/constraint khac.', 1;

    DECLARE @IndexName sysname, @IsConstraint bit, @Sql nvarchar(max);
    WHILE EXISTS (SELECT 1 FROM @UniqueIndexes)
    BEGIN
        SELECT TOP (1) @IndexName = IndexName, @IsConstraint = IsConstraint FROM @UniqueIndexes;
        SET @Sql = CASE WHEN @IsConstraint = 1
            THEN N'ALTER TABLE dbo.Stores DROP CONSTRAINT ' + QUOTENAME(@IndexName) + N';'
            ELSE N'DROP INDEX ' + QUOTENAME(@IndexName) + N' ON dbo.Stores;' END;
        EXEC sys.sp_executesql @Sql;
        DELETE FROM @UniqueIndexes WHERE IndexName = @IndexName;
    END;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE object_id = @StoreObjectId AND name = N'IX_Stores_ManagerEmployeeId')
        CREATE INDEX IX_Stores_ManagerEmployeeId ON dbo.Stores (ManagerEmployeeId);

    COMMIT TRANSACTION;
    PRINT '38 applied: mot quan ly co the phu trach nhieu cua hang.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
