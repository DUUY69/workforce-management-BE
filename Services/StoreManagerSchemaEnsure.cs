using System;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

public static class StoreManagerSchemaEnsure
{
	public static async Task EnsureAsync(IServiceProvider services)
	{
		using var scope = services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
		try
		{
			var provider = db.Database.ProviderName ?? "";
			if (provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
			{
				await db.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'dbo.StoreManagers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.StoreManagers (
        StoreId INT NOT NULL,
        EmployeeId INT NOT NULL,
        AssignedAt DATETIME2 NOT NULL CONSTRAINT DF_StoreManagers_AssignedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT PK_StoreManagers PRIMARY KEY (StoreId, EmployeeId),
        CONSTRAINT FK_StoreManagers_Stores FOREIGN KEY (StoreId) REFERENCES dbo.Stores(Id) ON DELETE CASCADE,
        CONSTRAINT FK_StoreManagers_Employees FOREIGN KEY (EmployeeId) REFERENCES dbo.Employees(Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_StoreManagers_EmployeeId ON dbo.StoreManagers (EmployeeId);
END
ELSE IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE object_id = OBJECT_ID(N'dbo.StoreManagers', N'U') AND name = N'IX_StoreManagers_EmployeeId'
)
BEGIN
    CREATE INDEX IX_StoreManagers_EmployeeId ON dbo.StoreManagers (EmployeeId);
END

DECLARE @StoreObjectId INT = OBJECT_ID(N'dbo.Stores', N'U');
DECLARE @ManagerColumnId INT = COLUMNPROPERTY(@StoreObjectId, N'ManagerEmployeeId', 'ColumnId');
IF @StoreObjectId IS NOT NULL AND @ManagerColumnId IS NOT NULL
BEGIN
    DECLARE @UniqueIndexes TABLE (IndexId INT, IndexName SYSNAME, IsConstraint BIT);
    INSERT INTO @UniqueIndexes (IndexId, IndexName, IsConstraint)
    SELECT i.index_id, i.name, i.is_unique_constraint
    FROM sys.indexes i
    WHERE i.object_id = @StoreObjectId
      AND i.is_unique = 1
      AND i.type = 2
      AND EXISTS (
          SELECT 1 FROM sys.index_columns ic
          WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
            AND ic.key_ordinal = 1 AND ic.column_id = @ManagerColumnId
      )
      AND 1 = (
          SELECT COUNT(*) FROM sys.index_columns ic
          WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0
      )
      AND NOT EXISTS (
          SELECT 1 FROM sys.foreign_keys fk
          WHERE fk.referenced_object_id = @StoreObjectId AND fk.key_index_id = i.index_id
      );

    DECLARE @IndexName SYSNAME, @IsConstraint BIT, @Sql NVARCHAR(MAX);
    WHILE EXISTS (SELECT 1 FROM @UniqueIndexes)
    BEGIN
        SELECT TOP (1) @IndexName = IndexName, @IsConstraint = IsConstraint FROM @UniqueIndexes;
        SET @Sql = CASE WHEN @IsConstraint = 1
            THEN N'ALTER TABLE dbo.Stores DROP CONSTRAINT ' + QUOTENAME(@IndexName) + N';'
            ELSE N'DROP INDEX ' + QUOTENAME(@IndexName) + N' ON dbo.Stores;' END;
        EXEC sys.sp_executesql @Sql;
        DELETE FROM @UniqueIndexes WHERE IndexName = @IndexName;
    END;

    IF NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE object_id = @StoreObjectId AND name = N'IX_Stores_ManagerEmployeeId'
    )
    BEGIN
        CREATE INDEX IX_Stores_ManagerEmployeeId ON dbo.Stores (ManagerEmployeeId);
    END;

    INSERT INTO dbo.StoreManagers (StoreId, EmployeeId, AssignedAt)
    SELECT s.Id, s.ManagerEmployeeId, SYSUTCDATETIME()
    FROM dbo.Stores s
    INNER JOIN dbo.Employees e ON e.Id = s.ManagerEmployeeId
    WHERE s.ManagerEmployeeId IS NOT NULL
      AND NOT EXISTS (
          SELECT 1 FROM dbo.StoreManagers sm
          WHERE sm.StoreId = s.Id AND sm.EmployeeId = s.ManagerEmployeeId
      );
END
");
			}
			else if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) || provider.Contains("Postgre", StringComparison.OrdinalIgnoreCase))
			{
				await db.Database.ExecuteSqlRawAsync(@"
CREATE TABLE IF NOT EXISTS ""StoreManagers"" (
    ""StoreId"" INT NOT NULL REFERENCES ""Stores""(""Id"") ON DELETE CASCADE,
    ""EmployeeId"" INT NOT NULL REFERENCES ""Employees""(""Id"") ON DELETE CASCADE,
    ""AssignedAt"" TIMESTAMPTZ NOT NULL DEFAULT (NOW() AT TIME ZONE 'utc'),
    PRIMARY KEY (""StoreId"", ""EmployeeId"")
);
CREATE INDEX IF NOT EXISTS ""IX_StoreManagers_EmployeeId"" ON ""StoreManagers"" (""EmployeeId"");

DO $$
DECLARE
    rec RECORD;
BEGIN
    FOR rec IN
        SELECT c.conname AS name, TRUE AS is_constraint
        FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid
        JOIN pg_namespace n ON n.oid = t.relnamespace
        JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY(c.conkey)
        WHERE n.nspname = current_schema()
          AND t.relname = 'Stores'
          AND c.contype = 'u'
          AND array_length(c.conkey, 1) = 1
          AND a.attname = 'ManagerEmployeeId'
        UNION ALL
        SELECT ic.relname AS name, FALSE AS is_constraint
        FROM pg_index ix
        JOIN pg_class t ON t.oid = ix.indrelid
        JOIN pg_namespace n ON n.oid = t.relnamespace
        JOIN pg_class ic ON ic.oid = ix.indexrelid
        JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ix.indkey[0]
        WHERE n.nspname = current_schema()
          AND t.relname = 'Stores'
          AND ix.indisunique
          AND NOT ix.indisprimary
          AND ix.indnatts = 1
          AND a.attname = 'ManagerEmployeeId'
          AND NOT EXISTS (SELECT 1 FROM pg_constraint c WHERE c.conindid = ix.indexrelid)
    LOOP
        IF rec.is_constraint THEN
            EXECUTE format('ALTER TABLE %I.%I DROP CONSTRAINT IF EXISTS %I', current_schema(), 'Stores', rec.name);
        ELSE
            EXECUTE format('DROP INDEX IF EXISTS %I.%I', current_schema(), rec.name);
        END IF;
    END LOOP;

    IF EXISTS (
        SELECT 1
        FROM information_schema.columns
        WHERE table_schema = current_schema()
          AND table_name = 'Stores'
          AND column_name = 'ManagerEmployeeId'
    ) THEN
        INSERT INTO ""StoreManagers"" (""StoreId"", ""EmployeeId"", ""AssignedAt"")
        SELECT s.""Id"", s.""ManagerEmployeeId"", (NOW() AT TIME ZONE 'utc')
        FROM ""Stores"" s
        INNER JOIN ""Employees"" e ON e.""Id"" = s.""ManagerEmployeeId""
        WHERE s.""ManagerEmployeeId"" IS NOT NULL
        ON CONFLICT (""StoreId"", ""EmployeeId"") DO NOTHING;
    END IF;
END $$;
");
			}
		}
		catch (Exception ex)
		{
			Console.WriteLine($"[StoreManagerSchemaEnsure] skipped/failed: {ex.Message}");
		}
	}
}
