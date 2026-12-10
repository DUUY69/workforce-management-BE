namespace WorkforceManagement.Api.Models.Payroll;

public class PayrollDetailDto
{
	public int Id { get; set; }

	public int EmployeeId { get; set; }

	public string EmployeeName { get; set; } = "";

	public string EmployeeCode { get; set; } = "";

	public string? BankAccountNo { get; set; }

	public string? BankName { get; set; }

	public string? BankAccountName { get; set; }

	public decimal WorkedDays { get; set; }

	/// <summary>Số ngày có mặt trong kỳ.</summary>
	public decimal AttendanceDays { get; set; }

	public decimal WorkedHours { get; set; }

	public decimal OvertimeHours { get; set; }

	public decimal BaseSalaryPerHour { get; set; }

	public string SalaryType { get; set; } = "Hourly";

	public decimal Coefficient { get; set; }

	public decimal GrossSalary { get; set; }

	public decimal Bonus { get; set; }

	public decimal DeliveryAllowance { get; set; }

	public decimal InsuranceDeduction { get; set; }

	public decimal Deduction { get; set; }

	public decimal NetSalary { get; set; }

	public string? Note { get; set; }

	/// <summary>None | Pending | Confirmed | AutoConfirmed</summary>
	public string EmployeeConfirmStatus { get; set; } = "None";

	public string? EmployeeConfirmedAt { get; set; }

	public List<PayrollDetailAllowanceDto> Allowances { get; set; } = new();
}

public class PayrollDetailAllowanceDto
{
	public int Id { get; set; }

	public string Code { get; set; } = "DELIVERY";

	public string Name { get; set; } = "Giao hàng";

	public string CalculationType { get; set; } = "PerUnit";

	public decimal Quantity { get; set; }

	public decimal UnitPrice { get; set; } = 8000;

	public decimal Amount { get; set; }

	public string? Note { get; set; }
}
