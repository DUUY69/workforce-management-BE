using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models;
using WorkforceManagement.Api.Models.Reports;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = "Admin,Manager")]
public class ReportsController : ControllerBase
{
	private readonly AppDbContext _db;

	public ReportsController(AppDbContext db)
	{
		_db = db;
	}

	/// <summary>
	/// Báo cáo NV theo cửa hàng: giờ làm + số tiền cần trả trong tháng (theo công Confirmed).
	/// </summary>
	[HttpGet("employee-labor")]
	public async Task<IActionResult> EmployeeLabor([FromQuery] int year, [FromQuery] int month, [FromQuery] int? storeId)
	{
		if (year < 2000 || month < 1 || month > 12)
		{
			return BadRequest(ApiResponse.Fail("Tháng/năm không hợp lệ."));
		}

		UserStoreScope scope = new UserStoreScope(_db, base.User);
		List<int>? managedStoreIds = await scope.GetManagedStoreIdsAsync();
		if (managedStoreIds != null && managedStoreIds.Count == 0)
		{
			return Ok(ApiResponse<List<EmployeeLaborReportRowDto>>.Ok(new List<EmployeeLaborReportRowDto>()));
		}
		if (storeId.HasValue && !(await scope.IsStoreFilterAllowedAsync(storeId)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền xem cửa hàng này."));
		}

		DateOnly dateFrom = new DateOnly(year, month, 1);
		DateOnly dateTo = dateFrom.AddMonths(1).AddDays(-1);

		IQueryable<Attendance> q = _db.Attendances.AsNoTracking()
			.Include(a => a.Employee).ThenInclude(e => e!.SalaryCoefficients)
			.Include(a => a.Store)
			.Where(a => a.WorkDate >= dateFrom && a.WorkDate <= dateTo
				&& a.Status == "Worked"
				&& a.ReviewStatus == "Confirmed"
				&& a.CheckOut != null);

		if (managedStoreIds != null)
			q = q.Where(a => managedStoreIds.Contains(a.StoreId));
		if (storeId.HasValue)
			q = q.Where(a => a.StoreId == storeId.Value);

		List<Attendance> list = await q.ToListAsync();

		List<EmployeeLaborReportRowDto> rows = list
			.GroupBy(a => new { a.EmployeeId, a.StoreId })
			.Select(g =>
			{
				Attendance sample = g.First();
				Employee? emp = sample.Employee;
				Store? store = sample.Store;
				decimal hoursPerCong = store?.StandardWorkHoursPerDay > 0m ? store.StandardWorkHoursPerDay : 8m;

				decimal workedHours = g.Sum(a => a.WorkedHours);
				const decimal overtimeHours = 0m;

				SalaryCoefficient? coef = emp?.SalaryCoefficients?
					.Where(sc => sc.EffectiveFrom <= dateFrom)
					.OrderByDescending(sc => sc.EffectiveFrom)
					.ThenByDescending(sc => sc.CreatedAt)
					.FirstOrDefault();

				decimal rate = coef?.BaseSalaryPerHour ?? 0m;
				decimal coefficient = (coef != null && coef.Coefficient > 0m) ? coef.Coefficient : 1m;
				string salaryType = coef?.SalaryType ?? "Hourly";

				decimal workedDays;
				decimal estimatedPay;
				if (string.Equals(salaryType, "Monthly", StringComparison.OrdinalIgnoreCase))
				{
					decimal cong = g.GroupBy(a => a.WorkDate)
						.Sum(day => Math.Min(1m, day.Sum(a => a.WorkedHours) / hoursPerCong));
					decimal fullMonthHours = 26m * hoursPerCong;
					if (workedHours >= fullMonthHours)
						cong = Math.Max(cong, 26m);
					workedDays = Math.Round(cong, 2);
					estimatedPay = Math.Round(rate * workedDays / 26m * coefficient, 0);
				}
				else
				{
					workedDays = g.Select(a => a.WorkDate).Distinct().Count();
					estimatedPay = 0m;
					foreach (Attendance a in g)
						estimatedPay += a.WorkedHours * rate * coefficient;
					estimatedPay = Math.Round(estimatedPay, 0);
				}

				return new EmployeeLaborReportRowDto
				{
					EmployeeId = g.Key.EmployeeId,
					EmployeeCode = emp?.EmployeeCode ?? "",
					EmployeeName = emp?.FullName ?? "",
					StoreId = g.Key.StoreId,
					StoreName = store?.Name ?? "",
					WorkedDays = workedDays,
					WorkedHours = Math.Round(workedHours, 2),
					OvertimeHours = Math.Round(overtimeHours, 2),
					SalaryType = salaryType,
					BaseRate = rate,
					Coefficient = coefficient,
					EstimatedPay = estimatedPay
				};
			})
			.OrderBy(r => r.StoreName)
			.ThenByDescending(r => r.EstimatedPay)
			.ThenBy(r => r.EmployeeName)
			.ToList();

		return Ok(ApiResponse<List<EmployeeLaborReportRowDto>>.Ok(rows));
	}
}
