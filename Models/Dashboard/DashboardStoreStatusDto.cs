namespace WorkforceManagement.Api.Models.Dashboard;

public class DashboardStoreStatusDto
{
	public int StoreId { get; set; }

	public string StoreName { get; set; } = "";

	public int Scheduled { get; set; }

	public int CheckedIn { get; set; }

	public int Late { get; set; }

	public int Absent { get; set; }

	public int Missing { get; set; }

	public decimal OvertimeHours { get; set; }

	/** Tổng giờ làm hôm nay (Worked, có CheckOut) — không phải số người check-in. */
	public decimal WorkedHours { get; set; }

	public decimal EstimatedLaborCost { get; set; }
	public decimal ActualLaborCost { get; set; }

	public int Score { get; set; }
}
