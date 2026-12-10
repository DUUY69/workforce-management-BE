using System.Collections.Generic;

namespace WorkforceManagement.Api.Models.Store;

public class UpdateStoreDto
{
	public string Name { get; set; } = "";

	public string? Address { get; set; }

	public string? Phone { get; set; }

	public string? Brand { get; set; }

	public string? Area { get; set; }

	public decimal? StandardWorkHoursPerDay { get; set; }

	public decimal? OvertimeRateMultiplier { get; set; }

	public int? ManagerEmployeeId { get; set; }

	public List<int>? ManagerEmployeeIds { get; set; }

	public string? CheckinCameraRtsp { get; set; }

	public bool? CheckinCameraEnabled { get; set; }

	public string? CheckinRoi { get; set; }
}
