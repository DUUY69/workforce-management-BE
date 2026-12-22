namespace WorkforceManagement.Api.Data;

public class TrainingCourse
{
    public int Id { get; set; }
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class TrainingCourseRevision
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public int RevisionNumber { get; set; }
    public string State { get; set; } = "Draft";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? YouTubeVideoId { get; set; }
    public int? PassPercent { get; set; }
    public int? MaxAttempts { get; set; }
    public string? FeedbackPolicy { get; set; } = "ScoreOnly";
    public string ContentFormat { get; set; } = "LegacyV3";
    public string CompletionMode { get; set; } = "Quiz";
    public ICollection<TrainingContentBlock> Blocks { get; set; } = new List<TrainingContentBlock>();
    public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    public int CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? PublishedByUserId { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime? ArchivedAt { get; set; }
    public string? PublishRequestKey { get; set; }
    public string? PublishRequestHash { get; set; }
    public string? PublishReceiptJson { get; set; }
    public ICollection<TrainingQuestion> Questions { get; set; } = new List<TrainingQuestion>();
}

public class TrainingQuestion
{
    public int Id { get; set; }
    public int RevisionId { get; set; }
    public int SortOrder { get; set; }
    public string Text { get; set; } = "";
    public string? Explanation { get; set; }
    public TrainingCourseRevision Revision { get; set; } = null!;
    public ICollection<TrainingOption> Options { get; set; } = new List<TrainingOption>();
}

public class TrainingOption
{
    public int Id { get; set; }
    public int RevisionId { get; set; }
    public int QuestionId { get; set; }
    public int SortOrder { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
    public TrainingQuestion Question { get; set; } = null!;
}

public class TrainingDeliveryBatch
{
    public int Id { get; set; }
    public int RevisionId { get; set; }
    public int ActorUserId { get; set; }
    public string RequestKey { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public string AudienceMode { get; set; } = "";
    public string AudienceJson { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public DateTime? DueAtUtc { get; set; }
    public string LatePolicy { get; set; } = "AllowLate";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int AddedCount { get; set; }
    public int SkippedCount { get; set; }
    public string ReceiptJson { get; set; } = "";
}

public class TrainingCourseAssignment
{
    public int Id { get; set; }
    public int RevisionId { get; set; }
    public int EmployeeId { get; set; }
    public int FirstDeliveryBatchId { get; set; }
    public string EmployeeCodeSnapshot { get; set; } = "";
    public string EmployeeNameSnapshot { get; set; } = "";
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public DateTime? OriginalDueAtUtc { get; set; }
    public DateTime? EffectiveDueAtUtc { get; set; }
    public string LatePolicy { get; set; } = "AllowLate";
    public DateTime? StartedAt { get; set; }
    public DateTime? LastActivityAt { get; set; }
    public double LastVideoPositionSeconds { get; set; }
    public double? VideoDurationSeconds { get; set; }
    public DateTime? VideoEndedAt { get; set; }
    public string? PlaybackSessionId { get; set; }
    public long LastVideoSequence { get; set; }
    public DateTime? QuizStartedAt { get; set; }
    public int DraftEpoch { get; set; } = 1;
    public int DraftVersion { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public int? AcknowledgedByUserId { get; set; }
    public string? AcknowledgementRequestKey { get; set; }
    public string? AcknowledgementRequestHash { get; set; }
    public string? AcknowledgementReceiptJson { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CompletionDueAtUtc { get; set; }
    public bool WasLate { get; set; }
    public TrainingCourseRevision Revision { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public ICollection<TrainingAssignmentStore> Stores { get; set; } = new List<TrainingAssignmentStore>();
}

public class TrainingAssignmentStore
{
    public int AssignmentId { get; set; }
    public int StoreId { get; set; }
    public string StoreNameSnapshot { get; set; } = "";
    public TrainingCourseAssignment Assignment { get; set; } = null!;
}

public class TrainingQuizDraftAnswer
{
    public int AssignmentId { get; set; }
    public int RevisionId { get; set; }
    public int QuestionId { get; set; }
    public int SelectedOptionId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class TrainingQuizAttempt
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public int RevisionId { get; set; }
    public int SubmittedDraftEpoch { get; set; }
    public string RequestKey { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public int CorrectCount { get; set; }
    public int QuestionCount { get; set; }
    public int PassPercent { get; set; }
    public bool IsPassed { get; set; }
    public ICollection<TrainingQuizAttemptAnswer> Answers { get; set; } = new List<TrainingQuizAttemptAnswer>();
}

public class TrainingQuizAttemptAnswer
{
    public int AttemptId { get; set; }
    public int RevisionId { get; set; }
    public int QuestionId { get; set; }
    public int SelectedOptionId { get; set; }
    public bool IsCorrect { get; set; }
    public TrainingQuizAttempt Attempt { get; set; } = null!;
}

public class TrainingAssignmentAdjustment
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public string Kind { get; set; } = "";
    public int? ExtraAttempts { get; set; }
    public DateTime? OldDueAtUtc { get; set; }
    public DateTime? NewDueAtUtc { get; set; }
    public string Reason { get; set; } = "";
    public int ActorUserId { get; set; }
    public string RequestKey { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string ReceiptJson { get; set; } = "";
}
