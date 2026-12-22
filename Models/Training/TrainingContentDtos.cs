namespace WorkforceManagement.Api.Models.Training;

public class TrainingContentDraftInput : TrainingDraftInput
{
    public string CompletionMode { get; set; } = "";
    public List<TrainingBlockInput> Blocks { get; set; } = new();
}
public class TrainingBlockInput
{
    public int? Id { get; set; }
    public string? ClientKey { get; set; }
    public string Kind { get; set; } = "";
    public string? Text { get; set; }
    public int? AssetId { get; set; }
    public string? AltText { get; set; }
    public string? Caption { get; set; }
    public string? YouTubeUrl { get; set; }
}
public class TrainingAcknowledgementInput
{
    public string RequestKey { get; set; } = "";
    public int ExpectedRevisionId { get; set; }
}
