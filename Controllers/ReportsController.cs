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
			.Include(a => a.Employee).ThenInclude(e => e!.User)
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

		Dictionary<DateOnly, (decimal Multiplier, string Name)> holidayMap = (await _db.Holidays.AsNoTracking()
			.Where(h => h.IsActive && h.Date >= dateFrom && h.Date <= dateTo)
			.ToListAsync())
			.GroupBy(h => h.Date)
			.ToDictionary(g => g.Key, g =>
			{
				Holiday h = g.First();
				return (h.Multiplier, string.IsNullOrWhiteSpace(h.Name) ? "Ngày lễ" : h.Name);
			});

		decimal standardCong = PayrollRules.GetStandardWorkDaysInMonth(year, month);
		DateOnly today = PayrollRules.GetVietnamToday();
		HashSet<int> managerIds = list
			.Select(a => a.Employee)
			.Where(e => e != null && PayrollRules.IsManager(e))
			.Select(e => e!.Id)
			.ToHashSet();
		Dictionary<int, HashSet<DateOnly>> managerWorkedHolidaysAnyStore = new();
		if (managerIds.Count > 0 && holidayMap.Count > 0)
		{
			List<DateOnly> holDates = holidayMap.Keys.ToList();
			var workedHolPairs = await _db.Attendances.AsNoTracking()
				.Where(a => managerIds.Contains(a.EmployeeId)
					&& holDates.Contains(a.WorkDate)
					&& a.Status == "Worked"
					&& a.ReviewStatus == "Confirmed"
					&& a.CheckOut != null)
				.Select(a => new { a.EmployeeId, a.WorkDate })
				.Distinct()
				.ToListAsync();
			managerWorkedHolidaysAnyStore = workedHolPairs
				.GroupBy(x => x.EmployeeId)
				.ToDictionary(g => g.Key, g => g.Select(x => x.WorkDate).ToHashSet());
		}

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

				HashSet<DateOnly> workedHolSet = managerWorkedHolidaysAnyStore.TryGetValue(g.Key.EmployeeId, out var set)
					? set
					: new HashSet<DateOnly>();
				var paidHolidayOffs = emp != null
					? PayrollRules.GetManagerPaidHolidayOffDates(emp, g.Key.StoreId, holidayMap, workedHolSet, today)
					: new List<(DateOnly Date, string Name, decimal Multiplier)>();

				decimal workedDays;
				decimal estimatedPay;
				if (string.Equals(salaryType, "Monthly", StringComparison.OrdinalIgnoreCase))
				{
					decimal cong = g.GroupBy(a => a.WorkDate)
						.Sum(day =>
						{
							decimal dayHours = day.Sum(a => a.WorkedHours);
							return dayHours <= 0m ? 0m : Math.Min(1m, dayHours / hoursPerCong);
						}) + paidHolidayOffs.Count;
					workedDays = Math.Round(cong, 2, MidpointRounding.AwayFromZero);
					decimal congForPay = Math.Min(workedDays, standardCong);
					decimal monthlyPay = rate * coefficient;
					decimal dailyRate = monthlyPay / standardCong;
					decimal missingCong = Math.Max(0m, standardCong - congForPay);
					estimatedPay = Math.Max(0m, Math.Min(monthlyPay, Math.Round(monthlyPay - dailyRate * missingCong, 0, MidpointRounding.AwayFromZero)));
					foreach (DateOnly holidayDate in g.Select(a => a.WorkDate).Distinct())
					{
						if (holidayMap.TryGetValue(holidayDate, out var hol))
						{
							decimal extra = Math.Round(dailyRate * (hol.Multiplier - 1m), 0, MidpointRounding.AwayFromZero);
							if (extra > 0m) estimatedPay += extra;
						}
					}
				}
				else
				{
					workedDays = g.Select(a => a.WorkDate).Distinct().Count() + paidHolidayOffs.Count;
					estimatedPay = 0m;
					foreach (Attendance a in g)
					{
						decimal mult = holidayMap.TryGetValue(a.WorkDate, out var hol) ? hol.Multiplier : 1m;
						estimatedPay += a.WorkedHours * rate * coefficient * mult;
					}
					foreach (var _ in paidHolidayOffs)
					{
						estimatedPay += Math.Round(hoursPerCong * rate * coefficient, 0, MidpointRounding.AwayFromZero);
					}
					estimatedPay = Math.Round(estimatedPay, 0, MidpointRounding.AwayFromZero);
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
