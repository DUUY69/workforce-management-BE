-- SQL Server. Dung app truoc khi rollback; dien DB da xac minh.
-- Khong xoa phan cong. Neu co kiem nhiem, Admin phai quyet dinh du lieu truoc khi dung code cu.
-- Index can khoa schema; chay trong cua so bao tri, thoi gian tuy so cua hang.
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

    -- Giu khoa den khi tao lai unique index, tranh phan cong moi chen vao giua hai buoc.
    IF EXISTS (SELECT ManagerEmployeeId FROM dbo.Stores WITH (TABLOCKX, HOLDLOCK)
               WHERE ManagerEmployeeId IS NOT NULL
               GROUP BY ManagerEmployeeId HAVING COUNT(*) > 1)
    BEGIN
        SELECT ManagerEmployeeId, COUNT(*) AS StoreCount FROM dbo.Stores
        WHERE ManagerEmployeeId IS NOT NULL
        GROUP BY ManagerEmployeeId HAVING COUNT(*) > 1;
        THROW 51005, 'Dang co quan ly nhieu cua hang. Dung rollback; khong tu xoa phan cong.', 1;
    END;

    IF EXISTS (SELECT 1 FROM sys.indexes i
               WHERE i.object_id = @StoreObjectId AND i.name = N'IX_Stores_ManagerEmployeeId'
                 AND (i.type <> 2 OR i.is_unique_constraint = 1 OR
                      1 <> (SELECT COUNT(*) FROM sys.index_columns ic
                            WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0) OR
                      NOT EXISTS (SELECT 1 FROM sys.index_columns ic
                                  WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
                                    AND ic.key_ordinal = 1 AND ic.column_id = @ManagerColumnId)))
        THROW 51004, 'Ten IX_Stores_ManagerEmployeeId da duoc dung cho index/constraint khac.', 1;

    IF EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = @StoreObjectId AND name = N'IX_Stores_ManagerEmployeeId' AND is_unique = 0)
        DROP INDEX IX_Stores_ManagerEmployeeId ON dbo.Stores;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes
                   WHERE object_id = @StoreObjectId AND name = N'IX_Stores_ManagerEmployeeId')
        CREATE UNIQUE INDEX IX_Stores_ManagerEmployeeId
            ON dbo.Stores (ManagerEmployeeId) WHERE ManagerEmployeeId IS NOT NULL;

    COMMIT TRANSACTION;
    PRINT '38 rolled back: mot quan ly toi da mot cua hang.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
