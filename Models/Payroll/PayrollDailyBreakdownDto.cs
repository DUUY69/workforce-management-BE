namespace WorkforceManagement.Api.Models.Payroll;

public class PayrollDailyBreakdownDto
{
	public int EmployeeId { get; set; }

	public string EmployeeName { get; set; } = "";

	public string EmployeeCode { get; set; } = "";

	public int Month { get; set; }

	public int Year { get; set; }

	public string SalaryType { get; set; } = "Hourly";

	public decimal BaseSalaryPerHour { get; set; }

	public decimal Coefficient { get; set; }

	public decimal HoursPerCong { get; set; } = 8m;

	public int StandardWorkDays { get; set; }

	public List<PayrollDailyRowDto> Days { get; set; } = new();

	public decimal TotalHours { get; set; }

	public decimal TotalCong { get; set; }

	public decimal TotalPay { get; set; }
}

public class PayrollDailyRowDto
{
	public string WorkDate { get; set; } = "";

	public string CheckIn { get; set; } = "";

	public string CheckOut { get; set; } = "";

	public decimal Hours { get; set; }

	public decimal Cong { get; set; }

	public decimal Pay { get; set; }

	public string? HolidayName { get; set; }

	public decimal? HolidayMultiplier { get; set; }

	public string? Note { get; set; }
}
