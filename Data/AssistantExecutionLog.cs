using System.ComponentModel.DataAnnotations.Schema;

namespace WorkforceManagement.Api.Data;

[Table("AssistantExecutionLog")]
public class AssistantExecutionLog
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string Question { get; set; } = "";
    public string? QuestionNormalized { get; set; }
    public string? SkillChosen { get; set; }
    public double? Confidence { get; set; }
    public bool? Success { get; set; }
    public string? CorrectSkillId { get; set; }
    public string? FeedbackNote { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
