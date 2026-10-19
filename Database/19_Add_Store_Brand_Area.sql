USE WorkforceManagement;
GO

SET NOCOUNT ON;

IF COL_LENGTH('dbo.Stores', 'Brand') IS NULL
BEGIN
    ALTER TABLE dbo.Stores ADD Brand NVARCHAR(100) NULL;
END
GO

IF COL_LENGTH('dbo.Stores', 'Area') IS NULL
BEGIN
    ALTER TABLE dbo.Stores ADD Area NVARCHAR(100) NULL;
END
GO

;WITH src AS (
    SELECT
        s.Id,
        NameTrim = LTRIM(RTRIM(ISNULL(s.Name, N''))),
        AddrTrim = LTRIM(RTRIM(ISNULL(s.Address, N''))),
        DashPos = CHARINDEX(N'-', ISNULL(s.Name, N'')),
        LastCommaRev = CHARINDEX(N',', REVERSE(ISNULL(s.Address, N'')))
    FROM dbo.Stores s
)
UPDATE s
SET
    Brand = CASE
        WHEN (s.Brand IS NULL OR LTRIM(RTRIM(s.Brand)) = N'') THEN
            NULLIF(
                LTRIM(RTRIM(
                    CASE WHEN src.DashPos > 1 THEN LEFT(src.NameTrim, src.DashPos - 1) ELSE src.NameTrim END
                )),
                N''
            )
        ELSE s.Brand
    END,
    Area = CASE
        WHEN (s.Area IS NULL OR LTRIM(RTRIM(s.Area)) = N'') THEN
            NULLIF(
                LTRIM(RTRIM(
                    CASE
                        WHEN src.LastCommaRev > 0 THEN RIGHT(src.AddrTrim, src.LastCommaRev - 1)
                        ELSE src.AddrTrim
                    END
                )),
                N''
            )
        ELSE s.Area
    END,
    UpdatedAt = GETUTCDATE()
FROM dbo.Stores s
JOIN src ON src.Id = s.Id;
GO

PRINT N'Added Stores.Brand / Stores.Area and backfilled existing rows.';
