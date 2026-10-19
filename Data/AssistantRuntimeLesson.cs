using System.ComponentModel.DataAnnotations.Schema;

namespace WorkforceManagement.Api.Data;

[Table("AssistantRuntimeLesson")]
public class AssistantRuntimeLesson
{
    public int Id { get; set; }
    public string Pattern { get; set; } = "";
    public string? WrongSkillId { get; set; }
    public string? FixSkillId { get; set; }
    public string Source { get; set; } = "feedback";
    public bool Active { get; set; } = true;
    public long? SourceExecutionLogId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
