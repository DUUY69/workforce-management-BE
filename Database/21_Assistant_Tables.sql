SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'AssistantExecutionLog')
BEGIN
    CREATE TABLE AssistantExecutionLog (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId INT NOT NULL,
        Question NVARCHAR(500) NOT NULL,
        QuestionNormalized NVARCHAR(500) NULL,
        SkillChosen NVARCHAR(80) NULL,
        Confidence FLOAT NULL,
        Success BIT NULL,
        CorrectSkillId NVARCHAR(80) NULL,
        FeedbackNote NVARCHAR(500) NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WfAssistantExecutionLog_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WfAssistantExecutionLog_UserId ON AssistantExecutionLog(UserId, CreatedAt DESC);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'AssistantConversation')
BEGIN
    CREATE TABLE AssistantConversation (
        Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UserId INT NOT NULL,
        SessionId NVARCHAR(64) NULL,
        Question NVARCHAR(500) NOT NULL,
        Answer NVARCHAR(MAX) NOT NULL,
        Intent NVARCHAR(40) NULL,
        SkillId NVARCHAR(80) NULL,
        Confidence FLOAT NULL,
        ExecutionLogId BIGINT NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WfAssistantConversation_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WfAssistantConversation_UserId ON AssistantConversation(UserId, CreatedAt DESC);
    CREATE INDEX IX_WfAssistantConversation_Session ON AssistantConversation(UserId, SessionId, CreatedAt);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = 'AssistantRuntimeLesson')
BEGIN
    CREATE TABLE AssistantRuntimeLesson (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Pattern NVARCHAR(300) NOT NULL,
        WrongSkillId NVARCHAR(80) NULL,
        FixSkillId NVARCHAR(80) NULL,
        Source NVARCHAR(30) NOT NULL CONSTRAINT DF_WfAssistantRuntimeLesson_Source DEFAULT N'feedback',
        Active BIT NOT NULL CONSTRAINT DF_WfAssistantRuntimeLesson_Active DEFAULT 1,
        SourceExecutionLogId BIGINT NULL,
        CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_WfAssistantRuntimeLesson_CreatedAt DEFAULT GETUTCDATE()
    );
    CREATE INDEX IX_WfAssistantRuntimeLesson_Active ON AssistantRuntimeLesson(Active) WHERE Active = 1;
END
GO

PRINT 'Workforce assistant tables ready.';
