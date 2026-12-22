-- Run after 42_Training_Content.sql. Set the exact staging/production database.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @ExpectedDatabase sysname = NULL;
IF @ExpectedDatabase IS NULL OR DB_NAME()<>@ExpectedDatabase THROW 52000,N'Wrong database: set ExpectedDatabase to exact target.',1;
IF OBJECT_ID(N'dbo.TrainingContentBlocks',N'U') IS NULL THROW 52001,N'Apply SQL42 first.',1;
BEGIN TRY
BEGIN TRANSACTION;
ALTER TABLE dbo.TrainingContentBlocks DROP CONSTRAINT CK_TrainingBlock_Kind;
ALTER TABLE dbo.TrainingContentBlocks WITH CHECK ADD CONSTRAINT CK_TrainingBlock_Kind CHECK ([SortOrder]>0 AND (([Kind] IN ('Heading','Paragraph') AND [MediaAssetId] IS NULL AND [YouTubeVideoId] IS NULL) OR ([Kind]='Image' AND [Text] IS NULL AND [YouTubeVideoId] IS NULL) OR ([Kind]='Video' AND [Text] IS NULL AND ([MediaAssetId] IS NULL OR [YouTubeVideoId] IS NULL))));
COMMIT;
END TRY
BEGIN CATCH
IF @@TRANCOUNT>0 ROLLBACK;
THROW;
END CATCH;
