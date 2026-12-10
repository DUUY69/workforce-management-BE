using System;

namespace WorkforceManagement.Api.Data;

public class StoreManager
{
	public int StoreId { get; set; }

	public int EmployeeId { get; set; }

	public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

	public Store Store { get; set; } = null!;

	public Employee Employee { get; set; } = null!;
}
