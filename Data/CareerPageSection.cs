namespace WorkforceManagement.Api.Data;

public class CareerPageSection
{
	public int Id { get; set; }

	public string SectionKey { get; set; } = "";

	public string? Title { get; set; }

	public string? Subtitle { get; set; }

	public string? Content { get; set; }

	public string? ImageUrl { get; set; }

	public string? ExtraJson { get; set; }

	public int SortOrder { get; set; }

	public bool IsActive { get; set; } = true;

	public DateTime? UpdatedAt { get; set; }

	public int? UpdatedBy { get; set; }
}
