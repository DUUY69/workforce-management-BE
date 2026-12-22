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
IF COL_LENGTH('dbo.TrainingCourseRevisions','ContentFormat') IS NULL
BEGIN
IF OBJECT_ID(N'dbo.TrainingContentBlocks') IS NOT NULL OR OBJECT_ID(N'dbo.TrainingMediaAssets') IS NOT NULL OR OBJECT_ID(N'dbo.TrainingVideoProgress') IS NOT NULL THROW 52002,N'Partial v4 schema: investigate drift.',1;
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions DROP CONSTRAINT CK_TrainingRevision_PassPercent, CK_TrainingRevision_Feedback;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions ALTER COLUMN [YouTubeVideoId] nvarchar(32) NULL;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions ALTER COLUMN [PassPercent] int NULL;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions ALTER COLUMN [FeedbackPolicy] nvarchar(32) NULL;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions ADD ContentFormat nvarchar(20) NOT NULL CONSTRAINT DF_TrainingV4_ContentFormat DEFAULT ''LegacyV3'', CompletionMode nvarchar(24) NOT NULL CONSTRAINT DF_TrainingV4_CompletionMode DEFAULT ''Quiz'';');
EXEC(N'ALTER TABLE dbo.TrainingCourseAssignments ADD AcknowledgedAt datetime2 NULL,AcknowledgedByUserId int NULL,AcknowledgementRequestKey nvarchar(64) NULL,AcknowledgementRequestHash nvarchar(64) NULL,AcknowledgementReceiptJson nvarchar(max) NULL;');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions WITH CHECK ADD CONSTRAINT [CK_TrainingRevision_Feedback] CHECK ("FeedbackPolicy" IN (''ScoreOnly'',''ExplanationAfterSubmit''));');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions WITH CHECK ADD CONSTRAINT [CK_TrainingRevision_PassPercent] CHECK ("PassPercent" BETWEEN 1 AND 100);');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions WITH CHECK ADD CONSTRAINT [CK_TrainingRevision_Format] CHECK ("ContentFormat" IN (''LegacyV3'',''BlocksV4'') AND ("ContentFormat" <> ''LegacyV3'' OR ("YouTubeVideoId" IS NOT NULL AND "CompletionMode"=''Quiz'')));');
EXEC(N'ALTER TABLE dbo.TrainingCourseRevisions WITH CHECK ADD CONSTRAINT [CK_TrainingRevision_Mode] CHECK (("CompletionMode"=''Quiz'' AND "PassPercent" IS NOT NULL AND "PassPercent" BETWEEN 1 AND 100 AND "FeedbackPolicy" IS NOT NULL AND "FeedbackPolicy" IN (''ScoreOnly'',''ExplanationAfterSubmit'')) OR ("CompletionMode"=''Acknowledgement'' AND "PassPercent" IS NULL AND "FeedbackPolicy" IS NULL AND "MaxAttempts" IS NULL));');
EXEC(N'ALTER TABLE dbo.TrainingCourseAssignments WITH CHECK ADD CONSTRAINT [CK_TrainingAssignment_Ack] CHECK (("AcknowledgedAt" IS NULL AND "AcknowledgedByUserId" IS NULL AND "AcknowledgementRequestKey" IS NULL AND "AcknowledgementRequestHash" IS NULL AND "AcknowledgementReceiptJson" IS NULL) OR ("AcknowledgedAt" IS NOT NULL AND "AcknowledgedByUserId" IS NOT NULL AND "AcknowledgementRequestKey" IS NOT NULL AND "AcknowledgementRequestHash" IS NOT NULL AND "AcknowledgementReceiptJson" IS NOT NULL AND "CompletedAt" IS NOT NULL));');
EXEC(N'ALTER TABLE dbo.TrainingCourseAssignments WITH CHECK ADD CONSTRAINT [FK_TrainingCourseAssignments_Users_AcknowledgedByUserId] FOREIGN KEY ([AcknowledgedByUserId]) REFERENCES [Users] ([Id]);');
EXEC(N'CREATE TABLE [TrainingMediaAssets] (
    [Id] int NOT NULL IDENTITY,
    [StorageKey] nvarchar(64) NOT NULL,
    [ContentType] nvarchar(32) NOT NULL,
    [ByteLength] bigint NOT NULL,
    [UploadedByUserId] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TrainingMediaAssets] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_TrainingMedia_Size] CHECK ("ByteLength">0),
    CONSTRAINT [FK_TrainingMediaAssets_Users_UploadedByUserId] FOREIGN KEY ([UploadedByUserId]) REFERENCES [Users] ([Id])
);');
EXEC(N'CREATE TABLE [TrainingContentBlocks] (
    [Id] int NOT NULL IDENTITY,
    [RevisionId] int NOT NULL,
    [SortOrder] int NOT NULL,
    [Kind] nvarchar(20) NOT NULL,
    [Text] nvarchar(max) NULL,
    [MediaAssetId] int NULL,
    [AltText] nvarchar(500) NULL,
    [Caption] nvarchar(500) NULL,
    [YouTubeVideoId] nvarchar(32) NULL,
    CONSTRAINT [PK_TrainingContentBlocks] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_TrainingContentBlocks_Id_RevisionId] UNIQUE ([Id], [RevisionId]),
    CONSTRAINT [CK_TrainingBlock_Kind] CHECK ("SortOrder">0 AND (("Kind" IN (''Heading'',''Paragraph'') AND "MediaAssetId" IS NULL AND "YouTubeVideoId" IS NULL) OR ("Kind"=''Image'' AND "Text" IS NULL AND "YouTubeVideoId" IS NULL) OR ("Kind"=''Video'' AND "Text" IS NULL AND "MediaAssetId" IS NULL))),
    CONSTRAINT [FK_TrainingContentBlocks_TrainingCourseRevisions_RevisionId] FOREIGN KEY ([RevisionId]) REFERENCES [TrainingCourseRevisions] ([Id]),
    CONSTRAINT [FK_TrainingContentBlocks_TrainingMediaAssets_MediaAssetId] FOREIGN KEY ([MediaAssetId]) REFERENCES [TrainingMediaAssets] ([Id])
);');
EXEC(N'CREATE TABLE [TrainingVideoProgress] (
    [AssignmentId] int NOT NULL,
    [BlockId] int NOT NULL,
    [RevisionId] int NOT NULL,
    [LastPositionSeconds] float NOT NULL,
    [DurationSeconds] float NULL,
    [EndedAt] datetime2 NULL,
    [LastActivityAt] datetime2 NULL,
    [PlaybackSessionId] nvarchar(64) NOT NULL,
    [LastSequence] bigint NOT NULL,
    CONSTRAINT [PK_TrainingVideoProgress] PRIMARY KEY ([AssignmentId], [BlockId]),
    CONSTRAINT [CK_TrainingVideo_Position] CHECK ("LastPositionSeconds">=0 AND "LastSequence">=0 AND ("DurationSeconds" IS NULL OR ("DurationSeconds">0 AND "LastPositionSeconds"<="DurationSeconds"))),
    CONSTRAINT [FK_TrainingVideoProgress_TrainingContentBlocks_BlockId_RevisionId] FOREIGN KEY ([BlockId], [RevisionId]) REFERENCES [TrainingContentBlocks] ([Id], [RevisionId]),
    CONSTRAINT [FK_TrainingVideoProgress_TrainingCourseAssignments_AssignmentId_RevisionId] FOREIGN KEY ([AssignmentId], [RevisionId]) REFERENCES [TrainingCourseAssignments] ([Id], [RevisionId])
);');
EXEC(N'CREATE INDEX [IX_TrainingContentBlocks_MediaAssetId] ON [TrainingContentBlocks] ([MediaAssetId]);');
EXEC(N'CREATE UNIQUE INDEX [IX_TrainingContentBlocks_RevisionId_SortOrder] ON [TrainingContentBlocks] ([RevisionId], [SortOrder]);');
EXEC(N'CREATE UNIQUE INDEX [IX_TrainingMediaAssets_StorageKey] ON [TrainingMediaAssets] ([StorageKey]);');
EXEC(N'CREATE INDEX [IX_TrainingMediaAssets_UploadedByUserId] ON [TrainingMediaAssets] ([UploadedByUserId]);');
EXEC(N'CREATE INDEX [IX_TrainingVideoProgress_AssignmentId_RevisionId] ON [TrainingVideoProgress] ([AssignmentId], [RevisionId]);');
EXEC(N'CREATE INDEX [IX_TrainingVideoProgress_BlockId_RevisionId] ON [TrainingVideoProgress] ([BlockId], [RevisionId]);');
END;
IF EXISTS(SELECT 1 FROM (VALUES
(N'TrainingMediaAssets',N'Id',N'int',4,0),
(N'TrainingMediaAssets',N'StorageKey',N'nvarchar',128,0),
(N'TrainingMediaAssets',N'ContentType',N'nvarchar',64,0),
(N'TrainingMediaAssets',N'ByteLength',N'bigint',8,0),
(N'TrainingMediaAssets',N'UploadedByUserId',N'int',4,0),
(N'TrainingMediaAssets',N'CreatedAt',N'datetime2',8,0),
(N'TrainingContentBlocks',N'Id',N'int',4,0),
(N'TrainingContentBlocks',N'RevisionId',N'int',4,0),
(N'TrainingContentBlocks',N'SortOrder',N'int',4,0),
(N'TrainingContentBlocks',N'Kind',N'nvarchar',40,0),
(N'TrainingContentBlocks',N'Text',N'nvarchar',-1,1),
(N'TrainingContentBlocks',N'MediaAssetId',N'int',4,1),
(N'TrainingContentBlocks',N'AltText',N'nvarchar',1000,1),
(N'TrainingContentBlocks',N'Caption',N'nvarchar',1000,1),
(N'TrainingContentBlocks',N'YouTubeVideoId',N'nvarchar',64,1),
(N'TrainingVideoProgress',N'AssignmentId',N'int',4,0),
(N'TrainingVideoProgress',N'BlockId',N'int',4,0),
(N'TrainingVideoProgress',N'RevisionId',N'int',4,0),
(N'TrainingVideoProgress',N'LastPositionSeconds',N'float',8,0),
(N'TrainingVideoProgress',N'DurationSeconds',N'float',8,1),
(N'TrainingVideoProgress',N'EndedAt',N'datetime2',8,1),
(N'TrainingVideoProgress',N'LastActivityAt',N'datetime2',8,1),
(N'TrainingVideoProgress',N'PlaybackSessionId',N'nvarchar',128,0),
(N'TrainingVideoProgress',N'LastSequence',N'bigint',8,0),
(N'TrainingCourseRevisions',N'ContentFormat',N'nvarchar',40,0),
(N'TrainingCourseRevisions',N'CompletionMode',N'nvarchar',48,0),
(N'TrainingCourseRevisions',N'YouTubeVideoId',N'nvarchar',64,1),
(N'TrainingCourseRevisions',N'PassPercent',N'int',4,1),
(N'TrainingCourseRevisions',N'FeedbackPolicy',N'nvarchar',64,1),
(N'TrainingCourseAssignments',N'AcknowledgedAt',N'datetime2',8,1),
(N'TrainingCourseAssignments',N'AcknowledgedByUserId',N'int',4,1),
(N'TrainingCourseAssignments',N'AcknowledgementRequestKey',N'nvarchar',128,1),
(N'TrainingCourseAssignments',N'AcknowledgementRequestHash',N'nvarchar',128,1),
(N'TrainingCourseAssignments',N'AcknowledgementReceiptJson',N'nvarchar',-1,1)) e(T,C,Typ,L,N) LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(N'dbo.'+e.T) AND c.name=e.C WHERE c.column_id IS NULL OR TYPE_NAME(c.system_type_id)<>e.Typ OR c.max_length<>e.L OR c.is_nullable<>e.N) THROW 52003,N'V4 column drift detected.',1;
IF EXISTS(SELECT 1 FROM (VALUES
(N'TrainingMediaAssets',N'PK_TrainingMediaAssets'),
(N'TrainingMediaAssets',N'CK_TrainingMedia_Size'),
(N'TrainingMediaAssets',N'FK_TrainingMediaAssets_Users_UploadedByUserId'),
(N'TrainingContentBlocks',N'PK_TrainingContentBlocks'),
(N'TrainingContentBlocks',N'AK_TrainingContentBlocks_Id_RevisionId'),
(N'TrainingContentBlocks',N'CK_TrainingBlock_Kind'),
(N'TrainingContentBlocks',N'FK_TrainingContentBlocks_TrainingCourseRevisions_RevisionId'),
(N'TrainingContentBlocks',N'FK_TrainingContentBlocks_TrainingMediaAssets_MediaAssetId'),
(N'TrainingVideoProgress',N'PK_TrainingVideoProgress'),
(N'TrainingVideoProgress',N'CK_TrainingVideo_Position'),
(N'TrainingVideoProgress',N'FK_TrainingVideoProgress_TrainingContentBlocks_BlockId_RevisionId'),
(N'TrainingVideoProgress',N'FK_TrainingVideoProgress_TrainingCourseAssignments_AssignmentId_RevisionId'),
(N'TrainingCourseRevisions',N'CK_TrainingRevision_Format'),
(N'TrainingCourseRevisions',N'CK_TrainingRevision_Mode'),
(N'TrainingCourseAssignments',N'CK_TrainingAssignment_Ack'),
(N'TrainingCourseAssignments',N'FK_TrainingCourseAssignments_Users_AcknowledgedByUserId')) e(T,C) LEFT JOIN sys.objects o ON o.parent_object_id=OBJECT_ID(N'dbo.'+e.T) AND o.name=e.C WHERE o.object_id IS NULL) THROW 52004,N'V4 constraint drift detected.',1;
IF EXISTS(SELECT 1 FROM sys.foreign_keys WHERE parent_object_id IN(OBJECT_ID('dbo.TrainingContentBlocks'),OBJECT_ID('dbo.TrainingVideoProgress'),OBJECT_ID('dbo.TrainingMediaAssets')) AND (is_disabled=1 OR is_not_trusted=1 OR delete_referential_action<>0)) THROW 52005,N'Untrusted/unsafe Training FKs.',1;
IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE name IN('CK_TrainingRevision_Mode','CK_TrainingRevision_Format','CK_TrainingAssignment_Ack','CK_TrainingBlock_Kind','CK_TrainingMedia_Size','CK_TrainingVideo_Position') AND (is_disabled=1 OR is_not_trusted=1)) THROW 52006,N'Untrusted v4 checks.',1;
IF EXISTS(SELECT 1 FROM (VALUES
(N'TrainingContentBlocks',N'PK_TrainingContentBlocks',1,N'Id'),
(N'TrainingContentBlocks',N'AK_TrainingContentBlocks_Id_RevisionId',1,N'Id,RevisionId'),
(N'TrainingMediaAssets',N'PK_TrainingMediaAssets',1,N'Id'),
(N'TrainingVideoProgress',N'PK_TrainingVideoProgress',1,N'AssignmentId,BlockId'),
(N'TrainingContentBlocks',N'IX_TrainingContentBlocks_MediaAssetId',0,N'MediaAssetId'),
(N'TrainingContentBlocks',N'IX_TrainingContentBlocks_RevisionId_SortOrder',1,N'RevisionId,SortOrder'),
(N'TrainingMediaAssets',N'IX_TrainingMediaAssets_StorageKey',1,N'StorageKey'),
(N'TrainingMediaAssets',N'IX_TrainingMediaAssets_UploadedByUserId',0,N'UploadedByUserId'),
(N'TrainingVideoProgress',N'IX_TrainingVideoProgress_AssignmentId_RevisionId',0,N'AssignmentId,RevisionId'),
(N'TrainingVideoProgress',N'IX_TrainingVideoProgress_BlockId_RevisionId',0,N'BlockId,RevisionId')) e(T,N,U,K) LEFT JOIN sys.indexes i ON i.object_id=OBJECT_ID(N'dbo.'+e.T) AND i.name=e.N WHERE i.index_id IS NULL OR i.is_disabled=1 OR i.is_unique<>e.U OR i.has_filter<>0 OR e.K<>(SELECT STRING_AGG(CONVERT(nvarchar(max),c.name),',') WITHIN GROUP(ORDER BY ic.key_ordinal) FROM sys.index_columns ic JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0)) THROW 52007,N'V4 index/key drift detected.',1;
COMMIT; PRINT N'42 applied: v4 schema verified; legacy content/history unchanged.';
END TRY BEGIN CATCH IF @@TRANCOUNT>0 ROLLBACK; THROW; END CATCH;
