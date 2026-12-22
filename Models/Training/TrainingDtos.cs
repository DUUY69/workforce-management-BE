using System.Text.Json.Serialization;

namespace WorkforceManagement.Api.Models.Training;

public class TrainingDraftInput
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string YouTubeUrl { get; set; } = "";
    public int? PassPercent { get; set; }
    [JsonRequired] public int? MaxAttempts { get; set; }
    public string? FeedbackPolicy { get; set; } = "";
    public string? ConcurrencyStamp { get; set; }
    public List<TrainingQuestionInput> Questions { get; set; } = new();
}
public class TrainingQuestionInput
{
    public string Text { get; set; } = "";
    public string? Explanation { get; set; }
    public List<TrainingOptionInput> Options { get; set; } = new();
}
public class TrainingOptionInput
{
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}
public class TrainingPublishInput
{
    public string RequestKey { get; set; } = "";
    public string ExpectedStamp { get; set; } = "";
}
public class TrainingAudienceInput
{
    public string AudienceMode { get; set; } = "";
    public List<int> StoreIds { get; set; } = new();
    public List<int> EmployeeIds { get; set; } = new();
    public DateTimeOffset? DueAtUtc { get; set; }
    public string LatePolicy { get; set; } = "";
}
public class TrainingAssignInput : TrainingAudienceInput
{
    public string RequestKey { get; set; } = "";
    public string Fingerprint { get; set; } = "";
}
public class TrainingVideoProgressInput
{
    public string SessionId { get; set; } = "";
    public long Sequence { get; set; }
    public double PositionSeconds { get; set; }
    public double? DurationSeconds { get; set; }
    public string State { get; set; } = "";
}
public class TrainingAnswerInput
{
    public int QuestionId { get; set; }
    public int OptionId { get; set; }
}
public class TrainingQuizDraftInput
{
    public int ExpectedDraftEpoch { get; set; }
    public int ExpectedDraftVersion { get; set; }
    public List<TrainingAnswerInput> Answers { get; set; } = new();
}
public class TrainingSubmitInput
{
    public string RequestKey { get; set; } = "";
    public int ExpectedDraftEpoch { get; set; }
    public List<TrainingAnswerInput> Answers { get; set; } = new();
}
public class TrainingAdjustmentInput
{
    public string RequestKey { get; set; } = "";
    public string Kind { get; set; } = "";
    public int? ExtraAttempts { get; set; }
    public DateTimeOffset? NewDueAtUtc { get; set; }
    public string Reason { get; set; } = "";
}
public class TrainingReportQuery
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int? RevisionId { get; set; }
    public int? StoreId { get; set; }
    public int? EmployeeId { get; set; }
    public string? Status { get; set; }
    public bool? Active { get; set; }
}
public class TrainingSummaryDto
{
    public int AssignmentId { get; set; }
    public int CourseId { get; set; }
    public int RevisionId { get; set; }
    public int RevisionNumber { get; set; }
    public string ContentFormat { get; set; } = "LegacyV3";
    public string CompletionMode { get; set; } = "Quiz";
    public string? CompletionOutcome { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public string Title { get; set; } = "";
    public string RevisionState { get; set; } = "";
    public string LearningStatus { get; set; } = "";
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public object Stores { get; set; } = Array.Empty<object>();
    public DateTime? StartedAt { get; set; }
    public DateTime? LastActivityAt { get; set; }
    public double LastVideoPositionSeconds { get; set; }
    public double? VideoDurationSeconds { get; set; }
    public DateTime? VideoEndedAt { get; set; }
    public DateTime? QuizStartedAt { get; set; }
    public int DraftAnsweredCount { get; set; }
    public int QuestionCount { get; set; }
    public int AttemptCount { get; set; }
    public double? LastScorePercent { get; set; }
    public bool IsPassed { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? DueAtUtc { get; set; }
    public string LatePolicy { get; set; } = "";
    public bool WasLate { get; set; }
}
public class TrainingDetailDto : TrainingSummaryDto
{
    public string? Description { get; set; }
    public string? YouTubeVideoId { get; set; }
    public int? PassPercent { get; set; }
    public int? MaxAttempts { get; set; }
    public int? EffectiveMaxAttempts { get; set; }
    public string? FeedbackPolicy { get; set; } = "";
    public object Blocks { get; set; } = Array.Empty<object>();
    public object VideoProgress { get; set; } = Array.Empty<object>();
    public bool CanAcknowledge { get; set; }
    public int? AcknowledgedByUserId { get; set; }
    public bool CanMutate { get; set; }
    public bool CanSubmit { get; set; }
    public string? BlockReason { get; set; }
    public int DraftEpoch { get; set; }
    public int DraftVersion { get; set; }
    public object DraftAnswers { get; set; } = Array.Empty<object>();
    public object Questions { get; set; } = Array.Empty<object>();
    public object Attempts { get; set; } = Array.Empty<object>();
}
public class TrainingAdminTrackingDto : TrainingDetailDto
{
    public DateTime? OriginalDueAtUtc { get; set; }
    public object Adjustments { get; set; } = Array.Empty<object>();
}
