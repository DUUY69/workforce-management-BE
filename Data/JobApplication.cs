namespace WorkforceManagement.Api.Data;

public class JobApplication
{
	public int Id { get; set; }

	public int JobPostingId { get; set; }

	public string FullName { get; set; } = "";

	public DateOnly? DateOfBirth { get; set; }

	public string? Gender { get; set; }

	public string? Phone { get; set; }

	public string? Email { get; set; }

	public string? NationalId { get; set; }

	public string? Address { get; set; }

	public string? EducationLevel { get; set; }

	public string? EmergencyContact { get; set; }

	public int? PreferredStoreId { get; set; }

	/// <summary>Cửa hàng được Admin chuyển hồ sơ tới — QL cửa hàng đó mới thấy.</summary>
	public int? AssignedStoreId { get; set; }

	public DateTime? AssignedAt { get; set; }

	public int? AssignedBy { get; set; }

	public string? AnswersJson { get; set; }

	public string Status { get; set; } = "New";

	public int? EmployeeId { get; set; }

	public string? Notes { get; set; }

	public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

	public int? ReviewedBy { get; set; }

	public DateTime? ReviewedAt { get; set; }

	public JobPosting JobPosting { get; set; } = null!;

	public Store? PreferredStore { get; set; }

	public Store? AssignedStore { get; set; }

	public Employee? Employee { get; set; }
}
