-- Training v4: blocks/media/per-video progress/acknowledgement. Run SQL41 first.
-- Set the exact target database. No seed or historical content rewrite.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @ExpectedDatabase sysname = NULL;
IF @ExpectedDatabase IS NULL OR DB_NAME()<>@ExpectedDatabase THROW 52000,N'Wrong database: set ExpectedDatabase to exact target.',1;
IF OBJECT_ID(N'dbo.TrainingCourseRevisions',N'U') IS NULL THROW 52001,N'Apply SQL41 baseline first.',1;
BEGIN TRY
BEGIN TRANSACTION;
DECLARE @Rows bigint;
SELECT @Rows=COUNT_BIG(*) FROM dbo.TrainingCourseRevisions WITH(TABLOCKX,HOLDLOCK);
IF COL_LENGTH('dbo.TrainingCourseRevisions','ContentFormat') IS NULL THROW 52010,N'V4 schema is not installed.',1;
EXEC(N'IF EXISTS(SELECT 1 FROM dbo.TrainingVideoProgress WITH(TABLOCKX,HOLDLOCK)) THROW 52011,N''V4 data exists; preserve history and use application roll-forward.'',1;');
EXEC(N'IF EXISTS(SELECT 1 FROM dbo.TrainingContentBlocks WITH(TABLOCKX,HOLDLOCK)) THROW 52011,N''V4 data exists; preserve history and use application roll-forward.'',1;');
EXEC(N'IF EXISTS(SELECT 1 FROM dbo.TrainingMediaAssets WITH(TABLOCKX,HOLDLOCK)) THROW 52011,N''V4 data exists; preserve history and use application roll-forward.'',1;');
EXEC(N'IF EXISTS(SELECT 1 FROM dbo.TrainingCourseRevisions WITH(TABLOCKX,HOLDLOCK) WHERE ContentFormat<>''LegacyV3'' OR CompletionMode<>''Quiz'') OR EXISTS(SELECT 1 FROM dbo.TrainingCourseAssignments WITH(TABLOCKX,HOLDLOCK) WHERE AcknowledgedAt IS NOT NULL) THROW 52011,N''V4 revision/completion exists; do not drop history.'',1;');
DROP TABLE dbo.TrainingVideoProgress; DROP TABLE dbo.TrainingContentBlocks; DROP TABLE dbo.TrainingMediaAssets;
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions DROP CONSTRAINT [CK_TrainingRevision_Format];');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions DROP CONSTRAINT [CK_TrainingRevision_Mode];');
EXEC(N'ALTER TABLE dbo.TrainingCourseAssignments DROP CONSTRAINT [CK_TrainingAssignment_Ack];');
EXEC(N'ALTER TABLE dbo.TrainingCourseAssignments DROP CONSTRAINT [FK_TrainingCourseAssignments_Users_AcknowledgedByUserId];');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions DROP CONSTRAINT DF_TrainingV4_ContentFormat,DF_TrainingV4_CompletionMode,CK_TrainingRevision_PassPercent,CK_TrainingRevision_Feedback;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions DROP COLUMN ContentFormat,CompletionMode;');
EXEC(N'ALTER TABLE dbo.TrainingCourseAssignments DROP COLUMN AcknowledgedAt,AcknowledgedByUserId,AcknowledgementRequestKey,AcknowledgementRequestHash,AcknowledgementReceiptJson;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions ALTER COLUMN [YouTubeVideoId] nvarchar(32) NOT NULL;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions ALTER COLUMN [PassPercent] int NOT NULL;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions ALTER COLUMN [FeedbackPolicy] nvarchar(32) NOT NULL;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions WITH CHECK ADD CONSTRAINT [CK_TrainingRevision_Feedback] CHECK ("FeedbackPolicy" IN (''ScoreOnly'',''ExplanationAfterSubmit''));');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions WITH CHECK ADD CONSTRAINT [CK_TrainingRevision_PassPercent] CHECK ("PassPercent" BETWEEN 1 AND 100);');
COMMIT; PRINT N'42 rolled back: empty v4 schema removed; legacy history retained.';
END TRY BEGIN CATCH IF @@TRANCOUNT>0 ROLLBACK; THROW; END CATCH;
