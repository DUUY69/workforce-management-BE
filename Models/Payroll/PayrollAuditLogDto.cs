namespace WorkforceManagement.Api.Models.Payroll;

public class PayrollAuditLogDto
{
	public int Id { get; set; }

	public string Action { get; set; } = "";

	public string? FromStatus { get; set; }

	public string? ToStatus { get; set; }

	public string? Message { get; set; }

	public string ChangedByName { get; set; } = "";

	public string CreatedAt { get; set; } = "";
}
