namespace WorkforceManagement.Api.Models.Payroll;

public class UpdatePayrollDetailDto
{
	public decimal? Bonus { get; set; }

	public decimal? DeliveryAllowance { get; set; }

	public decimal? Deduction { get; set; }

	public string? Note { get; set; }

	/** Admin override — lương gộp */
	public decimal? GrossSalary { get; set; }

	/** Admin override — ngày công */
	public decimal? WorkedDays { get; set; }

	/** Admin override — ngày đi làm */
	public decimal? AttendanceDays { get; set; }

	/** Admin override — tổng giờ */
	public decimal? WorkedHours { get; set; }

	/** Admin override — giờ OT */
	public decimal? OvertimeHours { get; set; }

	/** Admin override — mức lương (đ/giờ hoặc đ/tháng) */
	public decimal? BaseSalaryPerHour { get; set; }

	/** Admin — cập nhật luôn hồ sơ NV */
	public string? BankName { get; set; }

	public string? BankAccountName { get; set; }

	public string? BankAccountNo { get; set; }
}
