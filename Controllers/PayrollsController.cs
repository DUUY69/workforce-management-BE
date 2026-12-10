using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models;
using WorkforceManagement.Api.Models.Payroll;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Route("api/payrolls")]
[Authorize]
public class PayrollsController : ControllerBase
{
	private readonly PayrollService _svc;

	private readonly AppDbContext _db;

	private int CurrentUserId => int.Parse(base.User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier") ?? "0");

	private bool IsAdmin =>
		string.Equals(base.User.FindFirstValue(ClaimTypes.Role) ?? base.User.FindFirstValue("role"), "Admin", StringComparison.OrdinalIgnoreCase)
		|| string.Equals(base.User.FindFirstValue("http://schemas.microsoft.com/ws/2008/06/identity/claims/role"), "Admin", StringComparison.OrdinalIgnoreCase);

	private int? EmployeeId
	{
		get
		{
			string s = base.User.FindFirstValue("employeeId");
			if (!int.TryParse(s, out var result) || result <= 0)
			{
				return null;
			}
			return result;
		}
	}

	public PayrollsController(PayrollService svc, AppDbContext db)
	{
		_svc = svc;
		_db = db;
	}

	[HttpGet("my")]
	[Authorize(Roles = "Employee,Manager")]
	public async Task<IActionResult> GetMy()
	{
		if (!EmployeeId.HasValue)
		{
			return Ok(ApiResponse<List<PayrollDto>>.Ok(new List<PayrollDto>()));
		}
		List<PayrollDto> data = (await (from d in _db.PayrollDetails.Include((PayrollDetail d) => d.Payroll).ThenInclude((Payroll p) => p.Store).Include((PayrollDetail d) => d.Employee)
			where d.EmployeeId == EmployeeId.Value && (d.Payroll.Status == "Approved" || d.Payroll.Status == "Paid")
			orderby d.Payroll.Year descending, d.Payroll.Month descending
			select d).ToListAsync()).Select((PayrollDetail d) => new PayrollDto
		{
			Id = d.PayrollId,
			StoreId = d.Payroll.StoreId,
			StoreName = (d.Payroll.Store?.Name ?? ""),
			Month = d.Payroll.Month,
			Year = d.Payroll.Year,
			Status = d.Payroll.Status,
			TotalAmount = d.NetSalary,
			TotalWorkedHours = d.WorkedHours,
			TotalWorkedDays = d.WorkedDays,
			EmployeeCount = 1,
			ConfirmedEmployeeCount = (d.EmployeeConfirmStatus is "Confirmed" or "AutoConfirmed") ? 1 : 0,
			PendingConfirmCount = d.EmployeeConfirmStatus == "Pending" ? 1 : 0,
			CreatedAt = d.Payroll.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
			ApprovedAt = d.Payroll.ApprovedAt?.ToString("yyyy-MM-dd HH:mm"),
			EmployeeConfirmDeadline = d.Payroll.EmployeeConfirmDeadline?.ToString("yyyy-MM-dd HH:mm"),
			Details = new List<PayrollDetailDto> { MapDetail(d) }
		}).ToList();
		return Ok(ApiResponse<List<PayrollDto>>.Ok(data));
	}

	[HttpGet]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetAll([FromQuery] int? storeId, [FromQuery] int? month, [FromQuery] int? year, [FromQuery] string? status)
	{
		UserStoreScope scope = new UserStoreScope(_db, base.User);
		bool hasValue = storeId.HasValue;
		bool flag = hasValue;
		if (flag)
		{
			flag = !(await scope.IsStoreFilterAllowedAsync(storeId));
		}
		if (flag)
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền xem cửa hàng này."));
		}
		List<PayrollDto> list = await _svc.GetAllAsync(storeId, month, year, status);
		List<int> managedStoreIds = await scope.GetManagedStoreIdsAsync();
		if (managedStoreIds != null)
		{
			list = list.Where((PayrollDto p) => managedStoreIds.Contains(p.StoreId)).ToList();
		}
		return Ok(ApiResponse<List<PayrollDto>>.Ok(list));
	}

	[HttpGet("{id:int}")]
	[Authorize(Roles = "Admin,Manager,Employee")]
	public async Task<IActionResult> GetById(int id)
	{
		_ = 1;
		try
		{
			PayrollDto dto = await _svc.GetByIdAsync(id);
			string text = base.User.FindFirstValue("http://schemas.microsoft.com/ws/2008/06/identity/claims/role") ?? "";
			if (text == "Employee")
			{
				if (!EmployeeId.HasValue)
				{
					return StatusCode(403, ApiResponse.Fail("Không có quyền."));
				}
				if (dto.Status is not ("Approved" or "Paid"))
				{
					return StatusCode(403, ApiResponse.Fail("Phiếu lương chưa được duyệt."));
				}
				PayrollDetailDto payrollDetailDto = dto.Details.FirstOrDefault((PayrollDetailDto d) => d.EmployeeId == EmployeeId.Value);
				if (payrollDetailDto == null)
				{
					return StatusCode(403, ApiResponse.Fail("Không có quyền xem bảng lương này."));
				}
				dto.Details = new List<PayrollDetailDto> { payrollDetailDto };
				dto.TotalAmount = payrollDetailDto.NetSalary;
				return Ok(ApiResponse<PayrollDto>.Ok(dto));
			}
			UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
			if (!(await userStoreScope.CanAccessStoreAsync(dto.StoreId)))
			{
				return StatusCode(403, ApiResponse.Fail("Không có quyền xem bảng lương này."));
			}
			return Ok(ApiResponse<PayrollDto>.Ok(dto));
		}
		catch (KeyNotFoundException)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bảng lương."));
		}
	}

	[HttpPost("generate")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> Generate([FromBody] GeneratePayrollDto dto)
	{
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(dto.StoreId)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền tính lương cửa hàng này."));
		}
		try
		{
			return Ok(ApiResponse<PayrollDto>.Ok(await _svc.GenerateAsync(dto, CurrentUserId), "Tạo bảng lương thành công."));
		}
		catch (InvalidOperationException ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpPatch("{id:int}/approve")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> Approve(int id)
	{
		if (!(await CanAccessPayrollAsync(id)))
		{
			return PayrollForbidden();
		}
		try
		{
			return Ok(ApiResponse<PayrollDto>.Ok(await _svc.ApproveAsync(id, CurrentUserId), "Đã duyệt bảng lương."));
		}
		catch (Exception ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpPost("{id:int}/confirm-mine")]
	[Authorize(Roles = "Employee,Manager")]
	public async Task<IActionResult> ConfirmMine(int id)
	{
		if (!EmployeeId.HasValue)
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền."));
		}
		try
		{
			return Ok(ApiResponse<PayrollDto>.Ok(await _svc.ConfirmMineAsync(id, EmployeeId.Value), "Đã xác nhận phiếu lương."));
		}
		catch (KeyNotFoundException)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bảng lương."));
		}
		catch (Exception ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpPatch("{id:int}/pay")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> MarkPaid(int id)
	{
		if (!(await CanAccessPayrollAsync(id)))
		{
			return PayrollForbidden();
		}
		try
		{
			return Ok(ApiResponse<PayrollDto>.Ok(await _svc.MarkPaidAsync(id, CurrentUserId), "Đã đánh dấu đã trả lương."));
		}
		catch (Exception ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpPatch("{id:int}/revert-draft")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> RevertToDraft(int id)
	{
		if (!(await CanAccessPayrollAsync(id)))
		{
			return PayrollForbidden();
		}
		try
		{
			return Ok(ApiResponse<PayrollDto>.Ok(await _svc.RevertToDraftAsync(id, CurrentUserId), "Đã thu hồi về Nháp."));
		}
		catch (Exception ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpDelete("{id:int}")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> Delete(int id)
	{
		if (!(await CanAccessPayrollAsync(id)))
		{
			return PayrollForbidden();
		}
		try
		{
			await _svc.DeleteAsync(id, IsAdmin);
			return Ok(ApiResponse.Ok("Đã xóa bảng lương."));
		}
		catch (KeyNotFoundException)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bảng lương."));
		}
		catch (Exception ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpGet("{id:int}/details/{detailId:int}/daily")]
	[Authorize(Roles = "Admin,Manager,Employee")]
	public async Task<IActionResult> GetDailyBreakdown(int id, int detailId)
	{
		try
		{
			PayrollDailyBreakdownDto data = await _svc.GetDailyBreakdownAsync(id, detailId);
			string role = base.User.FindFirstValue("http://schemas.microsoft.com/ws/2008/06/identity/claims/role") ?? "";
			if (role == "Employee")
			{
				if (!EmployeeId.HasValue || data.EmployeeId != EmployeeId.Value)
				{
					return StatusCode(403, ApiResponse.Fail("Không có quyền xem chi tiết ngày làm này."));
				}
				PayrollDto payroll = await _svc.GetByIdAsync(id);
				if (payroll.Status is not ("Approved" or "Paid"))
				{
					return StatusCode(403, ApiResponse.Fail("Phiếu lương chưa được duyệt."));
				}
			}
			else if (!(await CanAccessPayrollAsync(id)))
			{
				return PayrollForbidden();
			}
			return Ok(ApiResponse<PayrollDailyBreakdownDto>.Ok(data));
		}
		catch (KeyNotFoundException ex)
		{
			return NotFound(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpPut("{id:int}/details/{detailId:int}")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> UpdateDetail(int id, int detailId, [FromBody] UpdatePayrollDetailDto dto)
	{
		if (!(await CanAccessPayrollAsync(id)))
		{
			return PayrollForbidden();
		}
		try
		{
			await _svc.UpdateDetailAsync(id, detailId, dto, CurrentUserId, IsAdmin);
			return Ok(ApiResponse.Ok("Cập nhật thành công."));
		}
        catch (SalaryChangeException) { throw; }
		catch (Exception ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpGet("{id:int}/logs")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetLogs(int id)
	{
		if (!(await CanAccessPayrollAsync(id)))
		{
			return PayrollForbidden();
		}
		if (!(await _db.Payrolls.AnyAsync(p => p.Id == id)))
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bảng lương."));
		}
		return Ok(ApiResponse<List<PayrollAuditLogDto>>.Ok(await _svc.GetLogsAsync(id)));
	}

	private async Task<bool> CanAccessPayrollAsync(int payrollId)
	{
		int num = await (from p in _db.Payrolls
			where p.Id == payrollId
			select p.StoreId).FirstOrDefaultAsync();
		if (num == 0)
		{
			return false;
		}
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		return await userStoreScope.CanAccessStoreAsync(num);
	}

	private static IActionResult PayrollForbidden()
	{
		return new ObjectResult(ApiResponse.Fail("Không có quyền thao tác bảng lương này."))
		{
			StatusCode = 403
		};
	}

	private static PayrollDetailDto MapDetail(PayrollDetail d)
	{
		return new PayrollDetailDto
		{
			Id = d.Id,
			EmployeeId = d.EmployeeId,
			EmployeeName = (d.Employee?.FullName ?? ""),
			EmployeeCode = (d.Employee?.EmployeeCode ?? ""),
			BankAccountNo = d.Employee?.BankAccountNo,
			BankName = BankText.ToUpperNoAccent(d.Employee?.BankName),
			BankAccountName = BankText.ToUpperNoAccent(d.Employee?.BankAccountName) ?? BankText.ToUpperNoAccent(d.Employee?.FullName),
			WorkedDays = d.WorkedDays,
			AttendanceDays = d.AttendanceDays,
			WorkedHours = d.WorkedHours,
			OvertimeHours = d.OvertimeHours,
			BaseSalaryPerHour = d.BaseSalaryPerHour,
			SalaryType = string.IsNullOrWhiteSpace(d.SalaryType) ? "Hourly" : d.SalaryType,
			Coefficient = d.Coefficient,
			GrossSalary = d.GrossSalary,
			Bonus = d.Bonus,
			DeliveryAllowance = d.DeliveryAllowance,
			InsuranceDeduction = d.InsuranceDeduction,
			Deduction = d.Deduction,
			NetSalary = d.NetSalary,
			Note = d.Note,
			EmployeeConfirmStatus = string.IsNullOrWhiteSpace(d.EmployeeConfirmStatus) ? "None" : d.EmployeeConfirmStatus,
			EmployeeConfirmedAt = d.EmployeeConfirmedAt?.ToString("yyyy-MM-dd HH:mm"),
			Allowances = (d.Allowances ?? new List<Data.PayrollDetailAllowance>()).Select(a => new PayrollDetailAllowanceDto
			{
				Id = a.Id,
				Code = a.Code,
				Name = a.Name,
				CalculationType = a.CalculationType,
				Quantity = a.Quantity,
				UnitPrice = a.UnitPrice,
				Amount = a.Amount,
				Note = a.Note
			}).ToList()
		};
	}
}
