using System.Collections.Generic;

namespace WorkforceManagement.Api.Models.Payroll;

public class PayrollDto
{
	public int Id { get; set; }

	public int StoreId { get; set; }

	public string StoreName { get; set; } = "";

	public int Month { get; set; }

	public int Year { get; set; }

	public int StandardWorkDays { get; set; }

	public string Status { get; set; } = "";

	public decimal TotalAmount { get; set; }

	/// <summary>Tổng giờ công (sum WorkedHours các dòng).</summary>
	public decimal TotalWorkedHours { get; set; }

	/// <summary>Tổng ngày công (sum WorkedDays).</summary>
	public decimal TotalWorkedDays { get; set; }

	/// <summary>Số dòng NV trong bảng.</summary>
	public int EmployeeCount { get; set; }

	/// <summary>NV đã xác nhận (Confirmed + AutoConfirmed).</summary>
	public int ConfirmedEmployeeCount { get; set; }

	/// <summary>NV còn chờ xác nhận (Pending).</summary>
	public int PendingConfirmCount { get; set; }

	public string CreatedAt { get; set; } = "";

	public string? CreatedByName { get; set; }

	public string? ApprovedAt { get; set; }

	public string? ApprovedByName { get; set; }

	/// <summary>Hạn NV xác nhận phiếu (UTC). Null nếu chưa duyệt.</summary>
	public string? EmployeeConfirmDeadline { get; set; }

	public int AuditLogCount { get; set; }

	public List<PayrollDetailDto> Details { get; set; } = new List<PayrollDetailDto>();
}
