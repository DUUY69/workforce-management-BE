namespace WorkforceManagement.Api.Data;

public class TrainingContentBlock
{
    public int Id { get; set; }
    public int RevisionId { get; set; }
    public int SortOrder { get; set; }
    public string Kind { get; set; } = "Paragraph";
    public string? Text { get; set; }
    public int? MediaAssetId { get; set; }
    public string? AltText { get; set; }
    public string? Caption { get; set; }
    public string? YouTubeVideoId { get; set; }
}
public class TrainingVideoProgress
{
    public int AssignmentId { get; set; }
    public int RevisionId { get; set; }
    public int BlockId { get; set; }
    public double LastPositionSeconds { get; set; }
    public double? DurationSeconds { get; set; }
    public DateTime? EndedAt { get; set; }
    public DateTime? LastActivityAt { get; set; }
    public string PlaybackSessionId { get; set; } = "";
    public long LastSequence { get; set; }
}
public class TrainingMediaAsset
{
    public int Id { get; set; }
    public string StorageKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long ByteLength { get; set; }
    public int UploadedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
}
