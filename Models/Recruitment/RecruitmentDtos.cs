namespace WorkforceManagement.Api.Models.Recruitment;

public class CareerPageSectionDto
{
	public int Id { get; set; }

	public string SectionKey { get; set; } = "";

	public string? Title { get; set; }

	public string? Subtitle { get; set; }

	public string? Content { get; set; }

	public string? ImageUrl { get; set; }

	public string? ExtraJson { get; set; }

	public int SortOrder { get; set; }

	public bool IsActive { get; set; }

	public string? UpdatedAt { get; set; }
}

public class SaveCareerPageSectionDto
{
	public string? Title { get; set; }

	public string? Subtitle { get; set; }

	public string? Content { get; set; }

	public string? ImageUrl { get; set; }

	public string? ExtraJson { get; set; }

	public int SortOrder { get; set; }

	public bool IsActive { get; set; } = true;
}

public class JobPostingDto
{
	public int Id { get; set; }

	public string Title { get; set; } = "";

	public string Slug { get; set; } = "";

	public string? Department { get; set; }

	public string? Location { get; set; }

	public int? StoreId { get; set; }

	public string? StoreName { get; set; }

	public string? Description { get; set; }

	public string? Requirements { get; set; }

	public string? Benefits { get; set; }

	public string Status { get; set; } = "";

	public string? PublishedAt { get; set; }

	public string? ClosedAt { get; set; }

	public string CreatedAt { get; set; } = "";

	public int ApplicationCount { get; set; }
}

public class SaveJobPostingDto
{
	public string Title { get; set; } = "";

	public string? Slug { get; set; }

	public string? Department { get; set; }

	public string? Location { get; set; }

	public int? StoreId { get; set; }

	public string? Description { get; set; }

	public string? Requirements { get; set; }

	public string? Benefits { get; set; }

	public string Status { get; set; } = "Draft";
}

public class JobApplicationDto
{
	public int Id { get; set; }

	public int JobPostingId { get; set; }

	public string JobTitle { get; set; } = "";

	public string FullName { get; set; } = "";

	public string? DateOfBirth { get; set; }

	public string? Gender { get; set; }

	public string? Phone { get; set; }

	public string? Email { get; set; }

	public string? NationalId { get; set; }

	public string? Address { get; set; }

	public string? EducationLevel { get; set; }

	public string? EmergencyContact { get; set; }

	public int? PreferredStoreId { get; set; }

	public string? PreferredStoreName { get; set; }

	public int? AssignedStoreId { get; set; }

	public string? AssignedStoreName { get; set; }

	public string? AssignedAt { get; set; }

	public string? AnswersJson { get; set; }

	public string Status { get; set; } = "";

	public int? EmployeeId { get; set; }

	public string? Notes { get; set; }

	public string SubmittedAt { get; set; } = "";

	public string? ReviewedAt { get; set; }
}

public class SubmitJobApplicationDto
{
	public int JobPostingId { get; set; }

	public string FullName { get; set; } = "";

	public string? DateOfBirth { get; set; }

	public string? Gender { get; set; }

	public string? Phone { get; set; }

	public string? Email { get; set; }

	public string? NationalId { get; set; }

	public string? Address { get; set; }

	public string? EducationLevel { get; set; }

	public string? EmergencyContact { get; set; }

	public int? PreferredStoreId { get; set; }

	public string? AnswersJson { get; set; }
}

public class UpdateApplicationStatusDto
{
	public string Status { get; set; } = "";

	public string? Notes { get; set; }

	/// <summary>Khi status = Hired: nếu trống hệ thống tự sinh username/password.</summary>
	public bool AutoCreateEmployee { get; set; } = true;

	public string? Username { get; set; }

	public string? Password { get; set; }

	public string? StartDate { get; set; }
}

public class AssignApplicationDto
{
	public int StoreId { get; set; }

	public string? Notes { get; set; }
}

public class ConvertApplicationDto
{
	public string Username { get; set; } = "";

	public string Password { get; set; } = "";

	public string? StartDate { get; set; }
}

public class SendInterviewInviteDto
{
	public string InterviewAt { get; set; } = "";

	public string Location { get; set; } = "";

	public string? Message { get; set; }
}

public class ApplyFormSchemaDto
{
	public string SectionKey { get; set; } = "apply_form";

	public string? Title { get; set; }

	public string? Subtitle { get; set; }

	/// <summary>JSON schema: pageTitle, sections[].fields[], options,...</summary>
	public string ExtraJson { get; set; } = "{}";

	public bool IsActive { get; set; } = true;

	public string? UpdatedAt { get; set; }
}

public class SaveApplyFormSchemaDto
{
	public string? Title { get; set; }

	public string? Subtitle { get; set; }

	public string ExtraJson { get; set; } = "{}";

	public bool IsActive { get; set; } = true;
}

public class CareerBlogPostDto
{
	public int Id { get; set; }

	public string Title { get; set; } = "";

	public string Slug { get; set; } = "";

	public string? Summary { get; set; }

	public string? Content { get; set; }

	public string? CoverImageUrl { get; set; }

	public bool IsPublished { get; set; }

	public string? PublishedAt { get; set; }

	public string CreatedAt { get; set; } = "";
}

public class SaveCareerBlogPostDto
{
	public string Title { get; set; } = "";

	public string? Slug { get; set; }

	public string? Summary { get; set; }

	public string? Content { get; set; }

	public string? CoverImageUrl { get; set; }

	public bool IsPublished { get; set; }
}

public class CareerStoreDto
{
	public int Id { get; set; }

	public string Name { get; set; } = "";

	public string? Address { get; set; }

	public string? Brand { get; set; }

	public string? Area { get; set; }
}
