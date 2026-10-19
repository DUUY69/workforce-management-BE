namespace WorkforceManagement.Api.Data;

public class JobPosting
{
	public int Id { get; set; }

	public string Title { get; set; } = "";

	public string Slug { get; set; } = "";

	public string? Department { get; set; }

	public string? Location { get; set; }

	public int? StoreId { get; set; }

	public string? Description { get; set; }

	public string? Requirements { get; set; }

	public string? Benefits { get; set; }

	public string Status { get; set; } = "Draft";

	public DateTime? PublishedAt { get; set; }

	public DateTime? ClosedAt { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	public DateTime? UpdatedAt { get; set; }

	public Store? Store { get; set; }

	public ICollection<JobApplication> Applications { get; set; } = new List<JobApplication>();
}
