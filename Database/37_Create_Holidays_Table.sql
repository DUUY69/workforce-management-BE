-- 37_Create_Holidays_Table.sql
-- Tạo bảng Holidays và index ngày duy nhất nếu chưa tồn tại (SQL Server)
USE WorkforceManagement;
GO

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Holidays]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Holidays] (
        [Id] INT IDENTITY(1,1) NOT NULL,
        [Date] DATE NOT NULL,
        [Name] NVARCHAR(200) NOT NULL,
        [Multiplier] DECIMAL(4,2) NOT NULL CONSTRAINT [DF_Holidays_Multiplier] DEFAULT (3.0),
        [IsActive] BIT NOT NULL CONSTRAINT [DF_Holidays_IsActive] DEFAULT (1),
        [CreatedAt] DATETIME2(7) NOT NULL CONSTRAINT [DF_Holidays_CreatedAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Holidays] PRIMARY KEY CLUSTERED ([Id] ASC)
    );

    CREATE UNIQUE NONCLUSTERED INDEX [IX_Holidays_Date] ON [dbo].[Holidays] ([Date] ASC);
    PRINT N'Created table dbo.Holidays and unique index IX_Holidays_Date successfully.';
END
ELSE
BEGIN
    PRINT N'Table dbo.Holidays already exists.';
END
GO
