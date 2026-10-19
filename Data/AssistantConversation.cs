using System.ComponentModel.DataAnnotations.Schema;

namespace WorkforceManagement.Api.Data;

[Table("AssistantConversation")]
public class AssistantConversation
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string? SessionId { get; set; }
    public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public string? Intent { get; set; }
    public string? SkillId { get; set; }
    public double? Confidence { get; set; }
    public long? ExecutionLogId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
