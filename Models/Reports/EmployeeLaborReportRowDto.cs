namespace WorkforceManagement.Api.Models.Reports;

public class EmployeeLaborReportRowDto
{
	public int EmployeeId { get; set; }

	public string EmployeeCode { get; set; } = "";

	public string EmployeeName { get; set; } = "";

	public int StoreId { get; set; }

	public string StoreName { get; set; } = "";

	public decimal WorkedDays { get; set; }

	public decimal WorkedHours { get; set; }

	public decimal OvertimeHours { get; set; }

	public string SalaryType { get; set; } = "Hourly";

	public decimal BaseRate { get; set; }

	public decimal Coefficient { get; set; } = 1m;

	/** Số tiền cần trả theo công Confirmed (chưa gồm PC/thưởng/BH trên bảng lương). */
	public decimal EstimatedPay { get; set; }
}
