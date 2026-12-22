-- Training v3: one YouTube video + quiz, progress and Admin tracking.
-- Set ExpectedDatabase to the exact target database before running in SSMS.
-- Additive schema only. Does not seed users or change existing business data.
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
DECLARE @ExpectedDatabase sysname = NULL;
IF @ExpectedDatabase IS NULL OR DB_NAME() <> @ExpectedDatabase
    THROW 51000, N'Wrong database. Set ExpectedDatabase to the exact target before running.', 1;
-- Roll back schema only before any training data has been created.
BEGIN TRY
BEGIN TRANSACTION;
DECLARE @Occupied bit=0;
IF OBJECT_ID(N'dbo.TrainingCourses',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingCourses] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingCourseRevisions',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingCourseRevisions] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingDeliveryBatches',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingDeliveryBatches] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingQuestions',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingQuestions] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingOptions',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingOptions] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingCourseAssignments',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingCourseAssignments] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingAssignmentAdjustments',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingAssignmentAdjustments] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingAssignmentStores',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingAssignmentStores] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingQuizAttempts',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingQuizAttempts] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingQuizDraftAnswers',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingQuizDraftAnswers] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingQuizAttemptAnswers',N'U') IS NOT NULL
BEGIN
 -- Hold the table lock until the enclosing transaction commits or rolls back.
 -- A concurrent writer must not insert between the empty check and DROP TABLE.
 EXEC sys.sp_executesql N'SELECT @occupied=CASE WHEN EXISTS (SELECT 1 FROM dbo.[TrainingQuizAttemptAnswers] WITH (TABLOCKX,HOLDLOCK)) THEN 1 ELSE 0 END',N'@occupied bit OUTPUT',@Occupied OUTPUT;
 IF @Occupied=1 THROW 51010,N'Training data exists (including draft/history). Schema rollback refused; retain data.',1;
END;
IF OBJECT_ID(N'dbo.TrainingQuizAttemptAnswers',N'U') IS NOT NULL DROP TABLE dbo.[TrainingQuizAttemptAnswers];
IF OBJECT_ID(N'dbo.TrainingQuizDraftAnswers',N'U') IS NOT NULL DROP TABLE dbo.[TrainingQuizDraftAnswers];
IF OBJECT_ID(N'dbo.TrainingQuizAttempts',N'U') IS NOT NULL DROP TABLE dbo.[TrainingQuizAttempts];
IF OBJECT_ID(N'dbo.TrainingAssignmentStores',N'U') IS NOT NULL DROP TABLE dbo.[TrainingAssignmentStores];
IF OBJECT_ID(N'dbo.TrainingAssignmentAdjustments',N'U') IS NOT NULL DROP TABLE dbo.[TrainingAssignmentAdjustments];
IF OBJECT_ID(N'dbo.TrainingCourseAssignments',N'U') IS NOT NULL DROP TABLE dbo.[TrainingCourseAssignments];
IF OBJECT_ID(N'dbo.TrainingOptions',N'U') IS NOT NULL DROP TABLE dbo.[TrainingOptions];
IF OBJECT_ID(N'dbo.TrainingQuestions',N'U') IS NOT NULL DROP TABLE dbo.[TrainingQuestions];
IF OBJECT_ID(N'dbo.TrainingDeliveryBatches',N'U') IS NOT NULL DROP TABLE dbo.[TrainingDeliveryBatches];
IF OBJECT_ID(N'dbo.TrainingCourseRevisions',N'U') IS NOT NULL DROP TABLE dbo.[TrainingCourseRevisions];
IF OBJECT_ID(N'dbo.TrainingCourses',N'U') IS NOT NULL DROP TABLE dbo.[TrainingCourses];

COMMIT TRANSACTION;
PRINT N'41 rolled back: empty Training schema removed. Existing workforce data retained.';
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK TRANSACTION;
 THROW;
END CATCH;
