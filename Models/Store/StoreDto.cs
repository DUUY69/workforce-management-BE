using System.Collections.Generic;

namespace WorkforceManagement.Api.Models.Store;

public class StoreManagerSummaryDto
{
	public int EmployeeId { get; set; }

	public string FullName { get; set; } = "";

	public string EmployeeCode { get; set; } = "";
}

public class StoreDto
{
	public int Id { get; set; }

	public string Name { get; set; } = "";

	public string? Address { get; set; }

	public string? Phone { get; set; }

	public string? Brand { get; set; }

	public string? Area { get; set; }

	public bool IsActive { get; set; }

	public int EmployeeCount { get; set; }

	public decimal StandardWorkHoursPerDay { get; set; }

	public decimal OvertimeRateMultiplier { get; set; }

	public int RequiredStaffPerDay { get; set; } = 5;

	public int? ManagerEmployeeId { get; set; }

	public string? ManagerName { get; set; }

	public string? ManagerCode { get; set; }

	public List<int> ManagerEmployeeIds { get; set; } = new();

	public List<StoreManagerSummaryDto> Managers { get; set; } = new();

	public string? CheckinCameraRtsp { get; set; }

	public bool CheckinCameraEnabled { get; set; }

	public string? CheckinRoi { get; set; }
 
	public string? QrSecretKey { get; set; }
}
