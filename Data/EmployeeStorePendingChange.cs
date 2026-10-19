using System;

namespace WorkforceManagement.Api.Data;

public class EmployeeStorePendingChange
{
	public int Id { get; set; }

	public int EmployeeId { get; set; }

	public int? OldPrimaryStoreId { get; set; }

	public int NewPrimaryStoreId { get; set; }

	public string? OldStoreIds { get; set; }

	public string NewStoreIds { get; set; } = "";

	public DateTime? ApplyDate { get; set; }

	public bool IsApplied { get; set; } = false;

	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

	public int CreatedBy { get; set; }

	public DateTime? AppliedAt { get; set; }

	public Employee? Employee { get; set; }
}
