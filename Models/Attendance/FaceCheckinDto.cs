namespace WorkforceManagement.Api.Models.Attendance;

public class FaceCheckinDto
{
	public string EmployeeCode { get; set; } = "";

	public int StoreId { get; set; }

	public double? Confidence { get; set; }

	/// <summary>"in" | "out" | "auto" (mặc định auto: tự quyết định theo trạng thái).</summary>
	public string? Action { get; set; }
}
