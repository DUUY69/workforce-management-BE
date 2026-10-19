using System;

namespace WorkforceManagement.Api.Data;

public class PayrollAuditLog
{
	public int Id { get; set; }

	public int PayrollId { get; set; }

	/// <summary>Created | StatusChanged | DetailUpdated</summary>
	public string Action { get; set; } = "";

	public string? FromStatus { get; set; }

	public string? ToStatus { get; set; }

	public string? Message { get; set; }

	public int ChangedBy { get; set; }

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	public Payroll Payroll { get; set; } = null!;

	public User ChangedByUser { get; set; } = null!;
}
