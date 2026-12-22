-- Training v3: one YouTube video + quiz, progress and Admin tracking.
-- Set ExpectedDatabase to the exact target database before running in SSMS.
-- Additive schema only. Does not seed users or change existing business data.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @ExpectedDatabase sysname = NULL;
IF @ExpectedDatabase IS NULL OR DB_NAME() <> @ExpectedDatabase
    THROW 51000, N'Wrong database. Set ExpectedDatabase to the exact target before running.', 1;
IF OBJECT_ID(N'dbo.Users',N'U') IS NULL OR OBJECT_ID(N'dbo.Employees',N'U') IS NULL OR OBJECT_ID(N'dbo.Stores',N'U') IS NULL
    THROW 51001, N'Existing workforce Users/Employees/Stores schema is required.', 1;
BEGIN TRY
BEGIN TRANSACTION;
IF OBJECT_ID(N'dbo.TrainingCourses', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingCourses] (
    [Id] int NOT NULL IDENTITY,
    [CreatedByUserId] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TrainingCourses] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_TrainingCourses_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id])
);
END;

IF OBJECT_ID(N'dbo.TrainingCourseRevisions', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingCourseRevisions] (
    [Id] int NOT NULL IDENTITY,
    [CourseId] int NOT NULL,
    [RevisionNumber] int NOT NULL,
    [State] nvarchar(20) NOT NULL,
    [Title] nvarchar(200) NOT NULL,
    [Description] nvarchar(max) NULL,
    [YouTubeVideoId] nvarchar(32) NOT NULL,
    [PassPercent] int NOT NULL,
    [MaxAttempts] int NULL,
    [FeedbackPolicy] nvarchar(32) NOT NULL,
    [ConcurrencyStamp] nvarchar(64) NOT NULL,
    [CreatedByUserId] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [PublishedByUserId] int NULL,
    [PublishedAt] datetime2 NULL,
    [ArchivedAt] datetime2 NULL,
    [PublishRequestKey] nvarchar(64) NULL,
    [PublishRequestHash] nvarchar(64) NULL,
    [PublishReceiptJson] nvarchar(max) NULL,
    CONSTRAINT [PK_TrainingCourseRevisions] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_TrainingRevision_Feedback] CHECK ("FeedbackPolicy" IN ('ScoreOnly','ExplanationAfterSubmit')),
    CONSTRAINT [CK_TrainingRevision_MaxAttempts] CHECK ("MaxAttempts" IS NULL OR "MaxAttempts" > 0),
    CONSTRAINT [CK_TrainingRevision_PassPercent] CHECK ("PassPercent" BETWEEN 1 AND 100),
    CONSTRAINT [CK_TrainingRevision_State] CHECK ("State" IN ('Draft','Published','Archived')),
    CONSTRAINT [FK_TrainingCourseRevisions_TrainingCourses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [TrainingCourses] ([Id]),
    CONSTRAINT [FK_TrainingCourseRevisions_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [Users] ([Id]),
    CONSTRAINT [FK_TrainingCourseRevisions_Users_PublishedByUserId] FOREIGN KEY ([PublishedByUserId]) REFERENCES [Users] ([Id])
);
END;

IF OBJECT_ID(N'dbo.TrainingDeliveryBatches', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingDeliveryBatches] (
    [Id] int NOT NULL IDENTITY,
    [RevisionId] int NOT NULL,
    [ActorUserId] int NOT NULL,
    [RequestKey] nvarchar(64) NOT NULL,
    [RequestHash] nvarchar(64) NOT NULL,
    [AudienceMode] nvarchar(24) NOT NULL,
    [AudienceJson] nvarchar(max) NOT NULL,
    [Fingerprint] nvarchar(64) NOT NULL,
    [DueAtUtc] datetime2 NULL,
    [LatePolicy] nvarchar(24) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [AddedCount] int NOT NULL,
    [SkippedCount] int NOT NULL,
    [ReceiptJson] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_TrainingDeliveryBatches] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_TrainingDeliveryBatches_Id_RevisionId] UNIQUE ([Id], [RevisionId]),
    CONSTRAINT [CK_TrainingDelivery_Late] CHECK ("LatePolicy" = 'AllowLate' OR ("LatePolicy" = 'BlockAfterDueDate' AND "DueAtUtc" IS NOT NULL)),
    CONSTRAINT [CK_TrainingDelivery_Mode] CHECK ("AudienceMode" IN ('AllActiveEmployees','Stores','Employees')),
    CONSTRAINT [FK_TrainingDeliveryBatches_TrainingCourseRevisions_RevisionId] FOREIGN KEY ([RevisionId]) REFERENCES [TrainingCourseRevisions] ([Id]),
    CONSTRAINT [FK_TrainingDeliveryBatches_Users_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [Users] ([Id])
);
END;

IF OBJECT_ID(N'dbo.TrainingQuestions', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingQuestions] (
    [Id] int NOT NULL IDENTITY,
    [RevisionId] int NOT NULL,
    [SortOrder] int NOT NULL,
    [Text] nvarchar(max) NOT NULL,
    [Explanation] nvarchar(max) NULL,
    CONSTRAINT [PK_TrainingQuestions] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_TrainingQuestions_Id_RevisionId] UNIQUE ([Id], [RevisionId]),
    CONSTRAINT [FK_TrainingQuestions_TrainingCourseRevisions_RevisionId] FOREIGN KEY ([RevisionId]) REFERENCES [TrainingCourseRevisions] ([Id])
);
END;

IF OBJECT_ID(N'dbo.TrainingOptions', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingOptions] (
    [Id] int NOT NULL IDENTITY,
    [RevisionId] int NOT NULL,
    [QuestionId] int NOT NULL,
    [SortOrder] int NOT NULL,
    [Text] nvarchar(max) NOT NULL,
    [IsCorrect] bit NOT NULL,
    CONSTRAINT [PK_TrainingOptions] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_TrainingOptions_Id_QuestionId_RevisionId] UNIQUE ([Id], [QuestionId], [RevisionId]),
    CONSTRAINT [FK_TrainingOptions_TrainingQuestions_QuestionId_RevisionId] FOREIGN KEY ([QuestionId], [RevisionId]) REFERENCES [TrainingQuestions] ([Id], [RevisionId])
);
END;

IF OBJECT_ID(N'dbo.TrainingCourseAssignments', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingCourseAssignments] (
    [Id] int NOT NULL IDENTITY,
    [RevisionId] int NOT NULL,
    [EmployeeId] int NOT NULL,
    [FirstDeliveryBatchId] int NOT NULL,
    [EmployeeCodeSnapshot] nvarchar(max) NOT NULL,
    [EmployeeNameSnapshot] nvarchar(max) NOT NULL,
    [AssignedAt] datetime2 NOT NULL,
    [OriginalDueAtUtc] datetime2 NULL,
    [EffectiveDueAtUtc] datetime2 NULL,
    [LatePolicy] nvarchar(24) NOT NULL,
    [StartedAt] datetime2 NULL,
    [LastActivityAt] datetime2 NULL,
    [LastVideoPositionSeconds] float NOT NULL,
    [VideoDurationSeconds] float NULL,
    [VideoEndedAt] datetime2 NULL,
    [PlaybackSessionId] nvarchar(64) NULL,
    [LastVideoSequence] bigint NOT NULL,
    [QuizStartedAt] datetime2 NULL,
    [DraftEpoch] int NOT NULL DEFAULT 1,
    [DraftVersion] int NOT NULL,
    [CompletedAt] datetime2 NULL,
    [CompletionDueAtUtc] datetime2 NULL,
    [WasLate] bit NOT NULL,
    CONSTRAINT [PK_TrainingCourseAssignments] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_TrainingCourseAssignments_Id_RevisionId] UNIQUE ([Id], [RevisionId]),
    CONSTRAINT [CK_TrainingAssignment_Draft] CHECK ("DraftEpoch" > 0 AND "DraftVersion" >= 0),
    CONSTRAINT [CK_TrainingAssignment_Late] CHECK ("LatePolicy" = 'AllowLate' OR ("LatePolicy" = 'BlockAfterDueDate' AND "EffectiveDueAtUtc" IS NOT NULL)),
    CONSTRAINT [CK_TrainingAssignment_Position] CHECK ("LastVideoPositionSeconds" >= 0 AND ("VideoDurationSeconds" IS NULL OR "VideoDurationSeconds" >= 0)),
    CONSTRAINT [FK_TrainingCourseAssignments_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([Id]),
    CONSTRAINT [FK_TrainingCourseAssignments_TrainingCourseRevisions_RevisionId] FOREIGN KEY ([RevisionId]) REFERENCES [TrainingCourseRevisions] ([Id]),
    CONSTRAINT [FK_TrainingCourseAssignments_TrainingDeliveryBatches_FirstDeliveryBatchId_RevisionId] FOREIGN KEY ([FirstDeliveryBatchId], [RevisionId]) REFERENCES [TrainingDeliveryBatches] ([Id], [RevisionId])
);
END;

IF OBJECT_ID(N'dbo.TrainingAssignmentAdjustments', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingAssignmentAdjustments] (
    [Id] int NOT NULL IDENTITY,
    [AssignmentId] int NOT NULL,
    [Kind] nvarchar(24) NOT NULL,
    [ExtraAttempts] int NULL,
    [OldDueAtUtc] datetime2 NULL,
    [NewDueAtUtc] datetime2 NULL,
    [Reason] nvarchar(max) NOT NULL,
    [ActorUserId] int NOT NULL,
    [RequestKey] nvarchar(64) NOT NULL,
    [RequestHash] nvarchar(64) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [ReceiptJson] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_TrainingAssignmentAdjustments] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_TrainingAdjustment_Kind] CHECK (("Kind" = 'GrantAttempts' AND "ExtraAttempts" IS NOT NULL AND "ExtraAttempts" > 0 AND "OldDueAtUtc" IS NULL AND "NewDueAtUtc" IS NULL) OR ("Kind" = 'ExtendDeadline' AND "ExtraAttempts" IS NULL AND "OldDueAtUtc" IS NOT NULL AND "NewDueAtUtc" IS NOT NULL AND "NewDueAtUtc" > "OldDueAtUtc")),
    CONSTRAINT [FK_TrainingAssignmentAdjustments_TrainingCourseAssignments_AssignmentId] FOREIGN KEY ([AssignmentId]) REFERENCES [TrainingCourseAssignments] ([Id]),
    CONSTRAINT [FK_TrainingAssignmentAdjustments_Users_ActorUserId] FOREIGN KEY ([ActorUserId]) REFERENCES [Users] ([Id])
);
END;

IF OBJECT_ID(N'dbo.TrainingAssignmentStores', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingAssignmentStores] (
    [AssignmentId] int NOT NULL,
    [StoreId] int NOT NULL,
    [StoreNameSnapshot] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_TrainingAssignmentStores] PRIMARY KEY ([AssignmentId], [StoreId]),
    CONSTRAINT [FK_TrainingAssignmentStores_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id]),
    CONSTRAINT [FK_TrainingAssignmentStores_TrainingCourseAssignments_AssignmentId] FOREIGN KEY ([AssignmentId]) REFERENCES [TrainingCourseAssignments] ([Id])
);
END;

IF OBJECT_ID(N'dbo.TrainingQuizAttempts', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingQuizAttempts] (
    [Id] int NOT NULL IDENTITY,
    [AssignmentId] int NOT NULL,
    [RevisionId] int NOT NULL,
    [SubmittedDraftEpoch] int NOT NULL,
    [RequestKey] nvarchar(64) NOT NULL,
    [RequestHash] nvarchar(64) NOT NULL,
    [SubmittedAt] datetime2 NOT NULL,
    [CorrectCount] int NOT NULL,
    [QuestionCount] int NOT NULL,
    [PassPercent] int NOT NULL,
    [IsPassed] bit NOT NULL,
    CONSTRAINT [PK_TrainingQuizAttempts] PRIMARY KEY ([Id]),
    CONSTRAINT [AK_TrainingQuizAttempts_Id_RevisionId] UNIQUE ([Id], [RevisionId]),
    CONSTRAINT [CK_TrainingAttempt_Counts] CHECK ("QuestionCount" > 0 AND "CorrectCount" >= 0 AND "CorrectCount" <= "QuestionCount" AND "PassPercent" BETWEEN 1 AND 100 AND "SubmittedDraftEpoch" > 0),
    CONSTRAINT [FK_TrainingQuizAttempts_TrainingCourseAssignments_AssignmentId_RevisionId] FOREIGN KEY ([AssignmentId], [RevisionId]) REFERENCES [TrainingCourseAssignments] ([Id], [RevisionId])
);
END;

IF OBJECT_ID(N'dbo.TrainingQuizDraftAnswers', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingQuizDraftAnswers] (
    [AssignmentId] int NOT NULL,
    [QuestionId] int NOT NULL,
    [RevisionId] int NOT NULL,
    [SelectedOptionId] int NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_TrainingQuizDraftAnswers] PRIMARY KEY ([AssignmentId], [QuestionId]),
    CONSTRAINT [FK_TrainingQuizDraftAnswers_TrainingCourseAssignments_AssignmentId_RevisionId] FOREIGN KEY ([AssignmentId], [RevisionId]) REFERENCES [TrainingCourseAssignments] ([Id], [RevisionId]),
    CONSTRAINT [FK_TrainingQuizDraftAnswers_TrainingOptions_SelectedOptionId_QuestionId_RevisionId] FOREIGN KEY ([SelectedOptionId], [QuestionId], [RevisionId]) REFERENCES [TrainingOptions] ([Id], [QuestionId], [RevisionId])
);
END;

IF OBJECT_ID(N'dbo.TrainingQuizAttemptAnswers', N'U') IS NULL
BEGIN
CREATE TABLE [TrainingQuizAttemptAnswers] (
    [AttemptId] int NOT NULL,
    [QuestionId] int NOT NULL,
    [RevisionId] int NOT NULL,
    [SelectedOptionId] int NOT NULL,
    [IsCorrect] bit NOT NULL,
    CONSTRAINT [PK_TrainingQuizAttemptAnswers] PRIMARY KEY ([AttemptId], [QuestionId]),
    CONSTRAINT [FK_TrainingQuizAttemptAnswers_TrainingOptions_SelectedOptionId_QuestionId_RevisionId] FOREIGN KEY ([SelectedOptionId], [QuestionId], [RevisionId]) REFERENCES [TrainingOptions] ([Id], [QuestionId], [RevisionId]),
    CONSTRAINT [FK_TrainingQuizAttemptAnswers_TrainingQuizAttempts_AttemptId_RevisionId] FOREIGN KEY ([AttemptId], [RevisionId]) REFERENCES [TrainingQuizAttempts] ([Id], [RevisionId])
);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingAssignmentAdjustments') AND name=N'IX_TrainingAssignmentAdjustments_ActorUserId')
BEGIN
CREATE INDEX [IX_TrainingAssignmentAdjustments_ActorUserId] ON [TrainingAssignmentAdjustments] ([ActorUserId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingAssignmentAdjustments') AND name=N'IX_TrainingAssignmentAdjustments_AssignmentId_RequestKey')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingAssignmentAdjustments_AssignmentId_RequestKey] ON [TrainingAssignmentAdjustments] ([AssignmentId], [RequestKey]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingAssignmentStores') AND name=N'IX_TrainingAssignmentStores_StoreId_AssignmentId')
BEGIN
CREATE INDEX [IX_TrainingAssignmentStores_StoreId_AssignmentId] ON [TrainingAssignmentStores] ([StoreId], [AssignmentId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourseAssignments') AND name=N'IX_TrainingCourseAssignments_EmployeeId_CompletedAt_AssignedAt')
BEGIN
CREATE INDEX [IX_TrainingCourseAssignments_EmployeeId_CompletedAt_AssignedAt] ON [TrainingCourseAssignments] ([EmployeeId], [CompletedAt], [AssignedAt]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourseAssignments') AND name=N'IX_TrainingCourseAssignments_FirstDeliveryBatchId_RevisionId')
BEGIN
CREATE INDEX [IX_TrainingCourseAssignments_FirstDeliveryBatchId_RevisionId] ON [TrainingCourseAssignments] ([FirstDeliveryBatchId], [RevisionId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourseAssignments') AND name=N'IX_TrainingCourseAssignments_RevisionId_EmployeeId')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingCourseAssignments_RevisionId_EmployeeId] ON [TrainingCourseAssignments] ([RevisionId], [EmployeeId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourseRevisions') AND name=N'IX_TrainingCourseRevisions_CourseId')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingCourseRevisions_CourseId] ON [TrainingCourseRevisions] ([CourseId]) WHERE "State" = 'Draft';
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourseRevisions') AND name=N'IX_TrainingCourseRevisions_CourseId_PublishRequestKey')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingCourseRevisions_CourseId_PublishRequestKey] ON [TrainingCourseRevisions] ([CourseId], [PublishRequestKey]) WHERE "PublishRequestKey" IS NOT NULL;
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourseRevisions') AND name=N'IX_TrainingCourseRevisions_CourseId_RevisionNumber')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingCourseRevisions_CourseId_RevisionNumber] ON [TrainingCourseRevisions] ([CourseId], [RevisionNumber]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourseRevisions') AND name=N'IX_TrainingCourseRevisions_CreatedByUserId')
BEGIN
CREATE INDEX [IX_TrainingCourseRevisions_CreatedByUserId] ON [TrainingCourseRevisions] ([CreatedByUserId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourseRevisions') AND name=N'IX_TrainingCourseRevisions_PublishedByUserId')
BEGIN
CREATE INDEX [IX_TrainingCourseRevisions_PublishedByUserId] ON [TrainingCourseRevisions] ([PublishedByUserId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingCourses') AND name=N'IX_TrainingCourses_CreatedByUserId')
BEGIN
CREATE INDEX [IX_TrainingCourses_CreatedByUserId] ON [TrainingCourses] ([CreatedByUserId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingDeliveryBatches') AND name=N'IX_TrainingDeliveryBatches_ActorUserId')
BEGIN
CREATE INDEX [IX_TrainingDeliveryBatches_ActorUserId] ON [TrainingDeliveryBatches] ([ActorUserId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingDeliveryBatches') AND name=N'IX_TrainingDeliveryBatches_RevisionId_RequestKey')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingDeliveryBatches_RevisionId_RequestKey] ON [TrainingDeliveryBatches] ([RevisionId], [RequestKey]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingOptions') AND name=N'IX_TrainingOptions_QuestionId')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingOptions_QuestionId] ON [TrainingOptions] ([QuestionId]) WHERE "IsCorrect" = 1;
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingOptions') AND name=N'IX_TrainingOptions_QuestionId_RevisionId')
BEGIN
CREATE INDEX [IX_TrainingOptions_QuestionId_RevisionId] ON [TrainingOptions] ([QuestionId], [RevisionId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingOptions') AND name=N'IX_TrainingOptions_QuestionId_SortOrder')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingOptions_QuestionId_SortOrder] ON [TrainingOptions] ([QuestionId], [SortOrder]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingQuestions') AND name=N'IX_TrainingQuestions_RevisionId_SortOrder')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingQuestions_RevisionId_SortOrder] ON [TrainingQuestions] ([RevisionId], [SortOrder]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingQuizAttemptAnswers') AND name=N'IX_TrainingQuizAttemptAnswers_AttemptId_RevisionId')
BEGIN
CREATE INDEX [IX_TrainingQuizAttemptAnswers_AttemptId_RevisionId] ON [TrainingQuizAttemptAnswers] ([AttemptId], [RevisionId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingQuizAttemptAnswers') AND name=N'IX_TrainingQuizAttemptAnswers_SelectedOptionId_QuestionId_RevisionId')
BEGIN
CREATE INDEX [IX_TrainingQuizAttemptAnswers_SelectedOptionId_QuestionId_RevisionId] ON [TrainingQuizAttemptAnswers] ([SelectedOptionId], [QuestionId], [RevisionId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingQuizAttempts') AND name=N'IX_TrainingQuizAttempts_AssignmentId_RequestKey')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingQuizAttempts_AssignmentId_RequestKey] ON [TrainingQuizAttempts] ([AssignmentId], [RequestKey]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingQuizAttempts') AND name=N'IX_TrainingQuizAttempts_AssignmentId_RevisionId')
BEGIN
CREATE INDEX [IX_TrainingQuizAttempts_AssignmentId_RevisionId] ON [TrainingQuizAttempts] ([AssignmentId], [RevisionId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingQuizAttempts') AND name=N'IX_TrainingQuizAttempts_AssignmentId_SubmittedDraftEpoch')
BEGIN
CREATE UNIQUE INDEX [IX_TrainingQuizAttempts_AssignmentId_SubmittedDraftEpoch] ON [TrainingQuizAttempts] ([AssignmentId], [SubmittedDraftEpoch]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingQuizDraftAnswers') AND name=N'IX_TrainingQuizDraftAnswers_AssignmentId_RevisionId')
BEGIN
CREATE INDEX [IX_TrainingQuizDraftAnswers_AssignmentId_RevisionId] ON [TrainingQuizDraftAnswers] ([AssignmentId], [RevisionId]);
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.TrainingQuizDraftAnswers') AND name=N'IX_TrainingQuizDraftAnswers_SelectedOptionId_QuestionId_RevisionId')
BEGIN
CREATE INDEX [IX_TrainingQuizDraftAnswers_SelectedOptionId_QuestionId_RevisionId] ON [TrainingQuizDraftAnswers] ([SelectedOptionId], [QuestionId], [RevisionId]);
END;

-- Fail closed on partial or incompatible installations rather than silently accepting drift.
IF EXISTS (
 SELECT 1 FROM (VALUES
(N'TrainingCourses',N'Id',N'int',4,0,1),
(N'TrainingCourses',N'CreatedByUserId',N'int',4,0,0),
(N'TrainingCourses',N'CreatedAt',N'datetime2',8,0,0),
(N'TrainingCourseRevisions',N'Id',N'int',4,0,1),
(N'TrainingCourseRevisions',N'CourseId',N'int',4,0,0),
(N'TrainingCourseRevisions',N'RevisionNumber',N'int',4,0,0),
(N'TrainingCourseRevisions',N'State',N'nvarchar',40,0,0),
(N'TrainingCourseRevisions',N'Title',N'nvarchar',400,0,0),
(N'TrainingCourseRevisions',N'Description',N'nvarchar',-1,1,0),
(N'TrainingCourseRevisions',N'YouTubeVideoId',N'nvarchar',64,0,0),
(N'TrainingCourseRevisions',N'PassPercent',N'int',4,0,0),
(N'TrainingCourseRevisions',N'MaxAttempts',N'int',4,1,0),
(N'TrainingCourseRevisions',N'FeedbackPolicy',N'nvarchar',64,0,0),
(N'TrainingCourseRevisions',N'ConcurrencyStamp',N'nvarchar',128,0,0),
(N'TrainingCourseRevisions',N'CreatedByUserId',N'int',4,0,0),
(N'TrainingCourseRevisions',N'CreatedAt',N'datetime2',8,0,0),
(N'TrainingCourseRevisions',N'PublishedByUserId',N'int',4,1,0),
(N'TrainingCourseRevisions',N'PublishedAt',N'datetime2',8,1,0),
(N'TrainingCourseRevisions',N'ArchivedAt',N'datetime2',8,1,0),
(N'TrainingCourseRevisions',N'PublishRequestKey',N'nvarchar',128,1,0),
(N'TrainingCourseRevisions',N'PublishRequestHash',N'nvarchar',128,1,0),
(N'TrainingCourseRevisions',N'PublishReceiptJson',N'nvarchar',-1,1,0),
(N'TrainingDeliveryBatches',N'Id',N'int',4,0,1),
(N'TrainingDeliveryBatches',N'RevisionId',N'int',4,0,0),
(N'TrainingDeliveryBatches',N'ActorUserId',N'int',4,0,0),
(N'TrainingDeliveryBatches',N'RequestKey',N'nvarchar',128,0,0),
(N'TrainingDeliveryBatches',N'RequestHash',N'nvarchar',128,0,0),
(N'TrainingDeliveryBatches',N'AudienceMode',N'nvarchar',48,0,0),
(N'TrainingDeliveryBatches',N'AudienceJson',N'nvarchar',-1,0,0),
(N'TrainingDeliveryBatches',N'Fingerprint',N'nvarchar',128,0,0),
(N'TrainingDeliveryBatches',N'DueAtUtc',N'datetime2',8,1,0),
(N'TrainingDeliveryBatches',N'LatePolicy',N'nvarchar',48,0,0),
(N'TrainingDeliveryBatches',N'CreatedAt',N'datetime2',8,0,0),
(N'TrainingDeliveryBatches',N'AddedCount',N'int',4,0,0),
(N'TrainingDeliveryBatches',N'SkippedCount',N'int',4,0,0),
(N'TrainingDeliveryBatches',N'ReceiptJson',N'nvarchar',-1,0,0),
(N'TrainingQuestions',N'Id',N'int',4,0,1),
(N'TrainingQuestions',N'RevisionId',N'int',4,0,0),
(N'TrainingQuestions',N'SortOrder',N'int',4,0,0),
(N'TrainingQuestions',N'Text',N'nvarchar',-1,0,0),
(N'TrainingQuestions',N'Explanation',N'nvarchar',-1,1,0),
(N'TrainingOptions',N'Id',N'int',4,0,1),
(N'TrainingOptions',N'RevisionId',N'int',4,0,0),
(N'TrainingOptions',N'QuestionId',N'int',4,0,0),
(N'TrainingOptions',N'SortOrder',N'int',4,0,0),
(N'TrainingOptions',N'Text',N'nvarchar',-1,0,0),
(N'TrainingOptions',N'IsCorrect',N'bit',1,0,0),
(N'TrainingCourseAssignments',N'Id',N'int',4,0,1),
(N'TrainingCourseAssignments',N'RevisionId',N'int',4,0,0),
(N'TrainingCourseAssignments',N'EmployeeId',N'int',4,0,0),
(N'TrainingCourseAssignments',N'FirstDeliveryBatchId',N'int',4,0,0),
(N'TrainingCourseAssignments',N'EmployeeCodeSnapshot',N'nvarchar',-1,0,0),
(N'TrainingCourseAssignments',N'EmployeeNameSnapshot',N'nvarchar',-1,0,0),
(N'TrainingCourseAssignments',N'AssignedAt',N'datetime2',8,0,0),
(N'TrainingCourseAssignments',N'OriginalDueAtUtc',N'datetime2',8,1,0),
(N'TrainingCourseAssignments',N'EffectiveDueAtUtc',N'datetime2',8,1,0),
(N'TrainingCourseAssignments',N'LatePolicy',N'nvarchar',48,0,0),
(N'TrainingCourseAssignments',N'StartedAt',N'datetime2',8,1,0),
(N'TrainingCourseAssignments',N'LastActivityAt',N'datetime2',8,1,0),
(N'TrainingCourseAssignments',N'LastVideoPositionSeconds',N'float',8,0,0),
(N'TrainingCourseAssignments',N'VideoDurationSeconds',N'float',8,1,0),
(N'TrainingCourseAssignments',N'VideoEndedAt',N'datetime2',8,1,0),
(N'TrainingCourseAssignments',N'PlaybackSessionId',N'nvarchar',128,1,0),
(N'TrainingCourseAssignments',N'LastVideoSequence',N'bigint',8,0,0),
(N'TrainingCourseAssignments',N'QuizStartedAt',N'datetime2',8,1,0),
(N'TrainingCourseAssignments',N'DraftEpoch',N'int',4,0,0),
(N'TrainingCourseAssignments',N'DraftVersion',N'int',4,0,0),
(N'TrainingCourseAssignments',N'CompletedAt',N'datetime2',8,1,0),
(N'TrainingCourseAssignments',N'CompletionDueAtUtc',N'datetime2',8,1,0),
(N'TrainingCourseAssignments',N'WasLate',N'bit',1,0,0),
(N'TrainingAssignmentAdjustments',N'Id',N'int',4,0,1),
(N'TrainingAssignmentAdjustments',N'AssignmentId',N'int',4,0,0),
(N'TrainingAssignmentAdjustments',N'Kind',N'nvarchar',48,0,0),
(N'TrainingAssignmentAdjustments',N'ExtraAttempts',N'int',4,1,0),
(N'TrainingAssignmentAdjustments',N'OldDueAtUtc',N'datetime2',8,1,0),
(N'TrainingAssignmentAdjustments',N'NewDueAtUtc',N'datetime2',8,1,0),
(N'TrainingAssignmentAdjustments',N'Reason',N'nvarchar',-1,0,0),
(N'TrainingAssignmentAdjustments',N'ActorUserId',N'int',4,0,0),
(N'TrainingAssignmentAdjustments',N'RequestKey',N'nvarchar',128,0,0),
(N'TrainingAssignmentAdjustments',N'RequestHash',N'nvarchar',128,0,0),
(N'TrainingAssignmentAdjustments',N'CreatedAt',N'datetime2',8,0,0),
(N'TrainingAssignmentAdjustments',N'ReceiptJson',N'nvarchar',-1,0,0),
(N'TrainingAssignmentStores',N'AssignmentId',N'int',4,0,0),
(N'TrainingAssignmentStores',N'StoreId',N'int',4,0,0),
(N'TrainingAssignmentStores',N'StoreNameSnapshot',N'nvarchar',-1,0,0),
(N'TrainingQuizAttempts',N'Id',N'int',4,0,1),
(N'TrainingQuizAttempts',N'AssignmentId',N'int',4,0,0),
(N'TrainingQuizAttempts',N'RevisionId',N'int',4,0,0),
(N'TrainingQuizAttempts',N'SubmittedDraftEpoch',N'int',4,0,0),
(N'TrainingQuizAttempts',N'RequestKey',N'nvarchar',128,0,0),
(N'TrainingQuizAttempts',N'RequestHash',N'nvarchar',128,0,0),
(N'TrainingQuizAttempts',N'SubmittedAt',N'datetime2',8,0,0),
(N'TrainingQuizAttempts',N'CorrectCount',N'int',4,0,0),
(N'TrainingQuizAttempts',N'QuestionCount',N'int',4,0,0),
(N'TrainingQuizAttempts',N'PassPercent',N'int',4,0,0),
(N'TrainingQuizAttempts',N'IsPassed',N'bit',1,0,0),
(N'TrainingQuizDraftAnswers',N'AssignmentId',N'int',4,0,0),
(N'TrainingQuizDraftAnswers',N'QuestionId',N'int',4,0,0),
(N'TrainingQuizDraftAnswers',N'RevisionId',N'int',4,0,0),
(N'TrainingQuizDraftAnswers',N'SelectedOptionId',N'int',4,0,0),
(N'TrainingQuizDraftAnswers',N'UpdatedAt',N'datetime2',8,0,0),
(N'TrainingQuizAttemptAnswers',N'AttemptId',N'int',4,0,0),
(N'TrainingQuizAttemptAnswers',N'QuestionId',N'int',4,0,0),
(N'TrainingQuizAttemptAnswers',N'RevisionId',N'int',4,0,0),
(N'TrainingQuizAttemptAnswers',N'SelectedOptionId',N'int',4,0,0),
(N'TrainingQuizAttemptAnswers',N'IsCorrect',N'bit',1,0,0)
 ) e(TableName,ColumnName,TypeName,MaxLength,IsNullable,IsIdentity)
 LEFT JOIN sys.columns c ON c.object_id=OBJECT_ID(N'dbo.'+e.TableName) AND c.name=e.ColumnName
 WHERE c.column_id IS NULL OR TYPE_NAME(c.system_type_id)<>e.TypeName OR c.max_length<>e.MaxLength
 OR c.is_nullable<>e.IsNullable OR c.is_identity<>e.IsIdentity
) THROW 51002, N'Training schema drift: columns differ from the released model. No changes committed.', 1;
IF EXISTS (
 SELECT 1 FROM (VALUES
(N'TrainingCourses',N'PK_TrainingCourses',N'PK'),
(N'TrainingCourses',N'FK_TrainingCourses_Users_CreatedByUserId',N'F'),
(N'TrainingCourseRevisions',N'PK_TrainingCourseRevisions',N'PK'),
(N'TrainingCourseRevisions',N'CK_TrainingRevision_Feedback',N'C'),
(N'TrainingCourseRevisions',N'CK_TrainingRevision_MaxAttempts',N'C'),
(N'TrainingCourseRevisions',N'CK_TrainingRevision_PassPercent',N'C'),
(N'TrainingCourseRevisions',N'CK_TrainingRevision_State',N'C'),
(N'TrainingCourseRevisions',N'FK_TrainingCourseRevisions_TrainingCourses_CourseId',N'F'),
(N'TrainingCourseRevisions',N'FK_TrainingCourseRevisions_Users_CreatedByUserId',N'F'),
(N'TrainingCourseRevisions',N'FK_TrainingCourseRevisions_Users_PublishedByUserId',N'F'),
(N'TrainingDeliveryBatches',N'PK_TrainingDeliveryBatches',N'PK'),
(N'TrainingDeliveryBatches',N'AK_TrainingDeliveryBatches_Id_RevisionId',N'UQ'),
(N'TrainingDeliveryBatches',N'CK_TrainingDelivery_Late',N'C'),
(N'TrainingDeliveryBatches',N'CK_TrainingDelivery_Mode',N'C'),
(N'TrainingDeliveryBatches',N'FK_TrainingDeliveryBatches_TrainingCourseRevisions_RevisionId',N'F'),
(N'TrainingDeliveryBatches',N'FK_TrainingDeliveryBatches_Users_ActorUserId',N'F'),
(N'TrainingQuestions',N'PK_TrainingQuestions',N'PK'),
(N'TrainingQuestions',N'AK_TrainingQuestions_Id_RevisionId',N'UQ'),
(N'TrainingQuestions',N'FK_TrainingQuestions_TrainingCourseRevisions_RevisionId',N'F'),
(N'TrainingOptions',N'PK_TrainingOptions',N'PK'),
(N'TrainingOptions',N'AK_TrainingOptions_Id_QuestionId_RevisionId',N'UQ'),
(N'TrainingOptions',N'FK_TrainingOptions_TrainingQuestions_QuestionId_RevisionId',N'F'),
(N'TrainingCourseAssignments',N'PK_TrainingCourseAssignments',N'PK'),
(N'TrainingCourseAssignments',N'AK_TrainingCourseAssignments_Id_RevisionId',N'UQ'),
(N'TrainingCourseAssignments',N'CK_TrainingAssignment_Draft',N'C'),
(N'TrainingCourseAssignments',N'CK_TrainingAssignment_Late',N'C'),
(N'TrainingCourseAssignments',N'CK_TrainingAssignment_Position',N'C'),
(N'TrainingCourseAssignments',N'FK_TrainingCourseAssignments_Employees_EmployeeId',N'F'),
(N'TrainingCourseAssignments',N'FK_TrainingCourseAssignments_TrainingCourseRevisions_RevisionId',N'F'),
(N'TrainingCourseAssignments',N'FK_TrainingCourseAssignments_TrainingDeliveryBatches_FirstDeliveryBatchId_RevisionId',N'F'),
(N'TrainingAssignmentAdjustments',N'PK_TrainingAssignmentAdjustments',N'PK'),
(N'TrainingAssignmentAdjustments',N'CK_TrainingAdjustment_Kind',N'C'),
(N'TrainingAssignmentAdjustments',N'FK_TrainingAssignmentAdjustments_TrainingCourseAssignments_AssignmentId',N'F'),
(N'TrainingAssignmentAdjustments',N'FK_TrainingAssignmentAdjustments_Users_ActorUserId',N'F'),
(N'TrainingAssignmentStores',N'PK_TrainingAssignmentStores',N'PK'),
(N'TrainingAssignmentStores',N'FK_TrainingAssignmentStores_Stores_StoreId',N'F'),
(N'TrainingAssignmentStores',N'FK_TrainingAssignmentStores_TrainingCourseAssignments_AssignmentId',N'F'),
(N'TrainingQuizAttempts',N'PK_TrainingQuizAttempts',N'PK'),
(N'TrainingQuizAttempts',N'AK_TrainingQuizAttempts_Id_RevisionId',N'UQ'),
(N'TrainingQuizAttempts',N'CK_TrainingAttempt_Counts',N'C'),
(N'TrainingQuizAttempts',N'FK_TrainingQuizAttempts_TrainingCourseAssignments_AssignmentId_RevisionId',N'F'),
(N'TrainingQuizDraftAnswers',N'PK_TrainingQuizDraftAnswers',N'PK'),
(N'TrainingQuizDraftAnswers',N'FK_TrainingQuizDraftAnswers_TrainingCourseAssignments_AssignmentId_RevisionId',N'F'),
(N'TrainingQuizDraftAnswers',N'FK_TrainingQuizDraftAnswers_TrainingOptions_SelectedOptionId_QuestionId_RevisionId',N'F'),
(N'TrainingQuizAttemptAnswers',N'PK_TrainingQuizAttemptAnswers',N'PK'),
(N'TrainingQuizAttemptAnswers',N'FK_TrainingQuizAttemptAnswers_TrainingOptions_SelectedOptionId_QuestionId_RevisionId',N'F'),
(N'TrainingQuizAttemptAnswers',N'FK_TrainingQuizAttemptAnswers_TrainingQuizAttempts_AttemptId_RevisionId',N'F')
 ) e(TableName,ConstraintName,ConstraintType)
 LEFT JOIN sys.objects o ON o.parent_object_id=OBJECT_ID(N'dbo.'+e.TableName) AND o.name=e.ConstraintName AND o.type=e.ConstraintType
 WHERE o.object_id IS NULL
) THROW 51003, N'Training schema drift: required keys/checks/foreign keys are missing.', 1;
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id IN
 (SELECT object_id FROM sys.tables WHERE name LIKE N'Training%') AND (is_disabled=1 OR is_not_trusted=1))
 OR EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id IN
 (SELECT object_id FROM sys.tables WHERE name LIKE N'Training%') AND (is_disabled=1 OR is_not_trusted=1))
 THROW 51004, N'Training constraints must be enabled and trusted.', 1;

IF EXISTS (
 SELECT 1 FROM (VALUES
(N'TrainingAssignmentAdjustments',N'IX_TrainingAssignmentAdjustments_ActorUserId',0,N'ActorUserId',N''),
(N'TrainingAssignmentAdjustments',N'IX_TrainingAssignmentAdjustments_AssignmentId_RequestKey',1,N'AssignmentId,RequestKey',N''),
(N'TrainingAssignmentStores',N'IX_TrainingAssignmentStores_StoreId_AssignmentId',0,N'StoreId,AssignmentId',N''),
(N'TrainingCourseAssignments',N'IX_TrainingCourseAssignments_EmployeeId_CompletedAt_AssignedAt',0,N'EmployeeId,CompletedAt,AssignedAt',N''),
(N'TrainingCourseAssignments',N'IX_TrainingCourseAssignments_FirstDeliveryBatchId_RevisionId',0,N'FirstDeliveryBatchId,RevisionId',N''),
(N'TrainingCourseAssignments',N'IX_TrainingCourseAssignments_RevisionId_EmployeeId',1,N'RevisionId,EmployeeId',N''),
(N'TrainingCourseRevisions',N'IX_TrainingCourseRevisions_CourseId',1,N'CourseId',N'"State" = ''Draft'''),
(N'TrainingCourseRevisions',N'IX_TrainingCourseRevisions_CourseId_PublishRequestKey',1,N'CourseId,PublishRequestKey',N'"PublishRequestKey" IS NOT NULL'),
(N'TrainingCourseRevisions',N'IX_TrainingCourseRevisions_CourseId_RevisionNumber',1,N'CourseId,RevisionNumber',N''),
(N'TrainingCourseRevisions',N'IX_TrainingCourseRevisions_CreatedByUserId',0,N'CreatedByUserId',N''),
(N'TrainingCourseRevisions',N'IX_TrainingCourseRevisions_PublishedByUserId',0,N'PublishedByUserId',N''),
(N'TrainingCourses',N'IX_TrainingCourses_CreatedByUserId',0,N'CreatedByUserId',N''),
(N'TrainingDeliveryBatches',N'IX_TrainingDeliveryBatches_ActorUserId',0,N'ActorUserId',N''),
(N'TrainingDeliveryBatches',N'IX_TrainingDeliveryBatches_RevisionId_RequestKey',1,N'RevisionId,RequestKey',N''),
(N'TrainingOptions',N'IX_TrainingOptions_QuestionId',1,N'QuestionId',N'"IsCorrect" = 1'),
(N'TrainingOptions',N'IX_TrainingOptions_QuestionId_RevisionId',0,N'QuestionId,RevisionId',N''),
(N'TrainingOptions',N'IX_TrainingOptions_QuestionId_SortOrder',1,N'QuestionId,SortOrder',N''),
(N'TrainingQuestions',N'IX_TrainingQuestions_RevisionId_SortOrder',1,N'RevisionId,SortOrder',N''),
(N'TrainingQuizAttemptAnswers',N'IX_TrainingQuizAttemptAnswers_AttemptId_RevisionId',0,N'AttemptId,RevisionId',N''),
(N'TrainingQuizAttemptAnswers',N'IX_TrainingQuizAttemptAnswers_SelectedOptionId_QuestionId_RevisionId',0,N'SelectedOptionId,QuestionId,RevisionId',N''),
(N'TrainingQuizAttempts',N'IX_TrainingQuizAttempts_AssignmentId_RequestKey',1,N'AssignmentId,RequestKey',N''),
(N'TrainingQuizAttempts',N'IX_TrainingQuizAttempts_AssignmentId_RevisionId',0,N'AssignmentId,RevisionId',N''),
(N'TrainingQuizAttempts',N'IX_TrainingQuizAttempts_AssignmentId_SubmittedDraftEpoch',1,N'AssignmentId,SubmittedDraftEpoch',N''),
(N'TrainingQuizDraftAnswers',N'IX_TrainingQuizDraftAnswers_AssignmentId_RevisionId',0,N'AssignmentId,RevisionId',N''),
(N'TrainingQuizDraftAnswers',N'IX_TrainingQuizDraftAnswers_SelectedOptionId_QuestionId_RevisionId',0,N'SelectedOptionId,QuestionId,RevisionId',N'')
 ) e(TableName,IndexName,IsUnique,KeyColumns,FilterDefinition)
 LEFT JOIN sys.indexes i ON i.object_id=OBJECT_ID(N'dbo.'+e.TableName) AND i.name=e.IndexName
 OUTER APPLY (SELECT STUFF((SELECT N','+c.name FROM sys.index_columns ic JOIN sys.columns c
 ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE ic.object_id=i.object_id AND ic.index_id=i.index_id AND ic.key_ordinal>0
 ORDER BY ic.key_ordinal FOR XML PATH(''),TYPE).value('.','nvarchar(max)'),1,1,N'') AS KeyColumns) k
 WHERE i.index_id IS NULL OR i.is_disabled=1 OR i.is_unique<>e.IsUnique OR k.KeyColumns<>e.KeyColumns
 OR LOWER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(COALESCE(i.filter_definition,N''),N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''),N'"',N''))
 <>LOWER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(e.FilterDefinition,N' ',N''),N'(',N''),N')',N''),N'[',N''),N']',N''),N'"',N''))
) THROW 51005, N'Training schema drift: required indexes differ from the released model.', 1;

COMMIT TRANSACTION;
PRINT N'41 applied: Training courses, quiz, progress and Admin tracking schema verified.';
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
