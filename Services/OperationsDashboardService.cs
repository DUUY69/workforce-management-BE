using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Dashboard;
using WorkforceManagement.Api.Models.Shift;

namespace WorkforceManagement.Api.Services;

public static class OperationsDashboardService
{
	private sealed class EmpBlock
	{
		public int EmployeeId { get; set; }

		public string EmployeeName { get; set; } = "";

		public int StoreId { get; set; }

		public string StoreName { get; set; } = "";

		public TimeOnly Start { get; set; }

		public TimeOnly End { get; set; }

		public int FirstRegId { get; set; }
	}

	private static readonly TimeSpan LateGrace = TimeSpan.FromMinutes(5.0);

	private static readonly TimeSpan MissingGrace = TimeSpan.FromMinutes(15.0);

	public static async Task<OperationsDashboardDto> BuildAsync(AppDbContext db, DateOnly workDate, IReadOnlyList<int>? storeIds, int? filterStoreId)
	{
		List<Store> stores = await (from s in db.Stores.AsNoTracking()
			where s.IsActive
			where storeIds == null || storeIds.Contains(s.Id)
			where !((int?)filterStoreId).HasValue || s.Id == ((int?)filterStoreId).Value
			orderby s.Name
			select s).ToListAsync();
		if (stores.Count == 0)
		{
			return new OperationsDashboardDto
			{
				WorkDate = workDate.ToString("yyyy-MM-dd")
			};
		}
		HashSet<int> storeIdSet = stores.Select((Store s) => s.Id).ToHashSet();
		DateOnly trendFrom = workDate.AddDays(-6);
		DateOnly scoreFrom = workDate.AddDays(-6);
		List<ShiftRegistration> shiftRegs = await (from r in db.ShiftRegistrations.AsNoTracking().Include((ShiftRegistration r) => r.Employee).ThenInclude((Employee e) => e.User)
				.Include((ShiftRegistration r) => r.Employee)
				.ThenInclude((Employee e) => e.SalaryCoefficients)
				.Include((ShiftRegistration r) => r.Store)
			where r.WorkDate >= scoreFrom && r.WorkDate <= workDate && r.Status == "Approved" && storeIdSet.Contains(r.StoreId)
			select r).ToListAsync();
		List<Attendance> list = await (from a in db.Attendances.AsNoTracking().Include((Attendance a) => a.Employee).ThenInclude((Employee e) => e.SalaryCoefficients)
				.Include((Attendance a) => a.Store)
			where a.WorkDate >= scoreFrom && a.WorkDate <= workDate && storeIdSet.Contains(a.StoreId)
			select a).ToListAsync();
		Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> attendanceIndex = BuildAttendanceIndex(list);
		Dictionary<DateOnly, List<EmpBlock>> blocksByDate = BuildBlocksByDate(shiftRegs, scoreFrom, workDate);
		Dictionary<string, List<DayLaborSummaryDto>> laborByDate = ShiftScheduleService.BuildDayLaborSummaries(shiftRegs, stores, trendFrom, workDate)
			.Where((DayLaborSummaryDto x) => storeIdSet.Contains(x.StoreId))
			.GroupBy((DayLaborSummaryDto x) => x.Date)
			.ToDictionary((IGrouping<string, DayLaborSummaryDto> g) => g.Key, (IGrouping<string, DayLaborSummaryDto> g) => g.ToList());
		List<ShiftRegistration> list2 = shiftRegs.Where((ShiftRegistration r) => r.WorkDate == workDate).ToList();
		List<Attendance> list3 = list.Where((Attendance a) => a.WorkDate == workDate).ToList();
		TimeOnly now = TimeOnly.FromDateTime(DateTime.Now);
		bool isToday = workDate == DateOnly.FromDateTime(DateTime.Today);
		List<EmpBlock> todayBlocks = blocksByDate.GetValueOrDefault(workDate) ?? BuildEmployeeBlocks(list2);
		List<DayLaborSummaryDto> list4 = (from x in ShiftScheduleService.BuildDayLaborSummaries(list2, stores, workDate, workDate)
			where storeIdSet.Contains(x.StoreId)
			select x).ToList();
		OperationsDashboardDto operationsDashboardDto = new OperationsDashboardDto
		{
			WorkDate = workDate.ToString("yyyy-MM-dd"),
			StoreId = filterStoreId,
			StoreName = ((!filterStoreId.HasValue) ? null : stores.FirstOrDefault()?.Name),
			Kpi = new DashboardKpiDto
			{
				TotalScheduled = todayBlocks.Select((EmpBlock b) => b.EmployeeId).Distinct().Count(),
				CheckedIn = list3.Count(delegate(Attendance a)
				{
					bool flag = a.Status == "Worked";
					bool flag2 = flag;
					if (flag2)
					{
						bool flag3;
						switch (a.ReviewStatus)
						{
						case "Open":
						case "PendingReview":
						case "Confirmed":
							flag3 = true;
							break;
						default:
							flag3 = false;
							break;
						}
						flag2 = flag3;
					}
					return flag2;
				}),
				Late = CountLateToday(todayBlocks, list3, attendanceIndex, workDate),
				OnLeave = list3.Count((Attendance a) => a.Status == "Absent" && a.ReviewStatus == "Confirmed"),
				TodayLaborCost = list4.Sum((DayLaborSummaryDto x) => x.EmployeeEstPay + x.ManagerEstPay)
			},
			MissingCheckIn = BuildMissingCheckIn(todayBlocks, list3, attendanceIndex, workDate, isToday, now),
			ShiftTimeline = BuildTimeline(todayBlocks, list3, attendanceIndex, workDate),
			CurrentlyWorking = (from x in list3.Where((Attendance a) => a.ReviewStatus == "Open" && a.ActualCheckIn.HasValue).Select(delegate(Attendance a)
				{
					EmpBlock empBlock = todayBlocks.FirstOrDefault((EmpBlock b) => b.EmployeeId == a.EmployeeId && b.StoreId == a.StoreId);
					return new DashboardWorkingEmployeeDto
					{
						EmployeeId = a.EmployeeId,
						EmployeeName = (a.Employee?.FullName ?? ""),
						StoreId = a.StoreId,
						StoreName = (a.Store?.Name ?? ""),
						Since = a.ActualCheckIn.Value.ToString("HH:mm"),
						ScheduledEnd = (empBlock?.End.ToString("HH:mm") ?? "—")
					};
				})
				orderby x.Since
				select x).ToList(),
			Labor = BuildLabor(stores, list2, list3, list4),
			Last7Days = Build7DayTrend(trendFrom, workDate, blocksByDate, list, attendanceIndex, laborByDate),
			Alerts = BuildAlerts(todayBlocks, list3, stores, list2, isToday, now, attendanceIndex, workDate)
		};
		operationsDashboardDto.TopDiligent = BuildTopDiligent(attendanceIndex, shiftRegs, scoreFrom, workDate);
		operationsDashboardDto.TopViolations = BuildTopViolations(attendanceIndex, shiftRegs, scoreFrom, workDate);
		operationsDashboardDto.StoreScore = BuildStoreScore(scoreFrom, workDate, shiftRegs, attendanceIndex, stores, storeIdSet);
		operationsDashboardDto.StoreStatus = BuildStoreStatus(stores, todayBlocks, list3, isToday, now, attendanceIndex, workDate, list4);
		return operationsDashboardDto;
	}

	/// <summary>Ca đã duyệt nhưng chưa có bản ghi chấm công — cùng logic panel Vận hành.</summary>
	public static async Task<List<DashboardMissingCheckInDto>> GetMissingCheckInsAsync(
		AppDbContext db, DateOnly workDate, IReadOnlyList<int>? storeIds)
	{
		var ctx = await LoadDayContextAsync(db, workDate, storeIds);
		if (ctx == null) return [];
		return BuildMissingCheckIn(ctx.Blocks, ctx.TodayAtt, ctx.Index, ctx.WorkDate, ctx.IsToday, ctx.Now);
	}

	/// <summary>Đi trễ theo ca đã duyệt — cùng logic KPI Trễ trên Vận hành.</summary>
	public static async Task<List<DashboardLateArrivalDto>> GetLateArrivalsAsync(
		AppDbContext db, DateOnly workDate, IReadOnlyList<int>? storeIds)
	{
		var ctx = await LoadDayContextAsync(db, workDate, storeIds);
		if (ctx == null) return [];
		return BuildLateArrivals(ctx.Blocks, ctx.TodayAtt, ctx.Index, ctx.WorkDate);
	}

	/// <summary>Quên checkout — Open, đã qua giờ kết thúc ca (cảnh báo Vận hành).</summary>
	public static async Task<List<DashboardForgotCheckoutDto>> GetForgotCheckoutsAsync(
		AppDbContext db, DateOnly workDate, IReadOnlyList<int>? storeIds)
	{
		var ctx = await LoadDayContextAsync(db, workDate, storeIds);
		if (ctx == null) return [];
		return BuildForgotCheckouts(ctx.Blocks, ctx.TodayAtt, ctx.IsToday, ctx.Now);
	}

	/// <summary>NV đang làm — ReviewStatus Open, đã có ActualCheckIn.</summary>
	public static async Task<List<DashboardWorkingEmployeeDto>> GetCurrentlyWorkingAsync(
		AppDbContext db, DateOnly workDate, IReadOnlyList<int>? storeIds)
	{
		var ctx = await LoadDayContextAsync(db, workDate, storeIds);
		if (ctx == null) return [];
		return BuildCurrentlyWorking(ctx.Blocks, ctx.TodayAtt);
	}

	/// <summary>CH thiếu nhân sự so với yêu cầu — cùng logic cảnh báo Vận hành.</summary>
	public static async Task<List<DashboardUnderstaffedStoreDto>> GetUnderstaffedStoresAsync(
		AppDbContext db, DateOnly workDate, IReadOnlyList<int>? storeIds)
	{
		var staffing = await GetStoreStaffingAsync(db, workDate, storeIds);
		return staffing.Where(s => s.ApprovedCount < s.RequiredCount).ToList();
	}

	/// <summary>Nhân sự ca theo CH — approved/required như dashboard.</summary>
	public static async Task<List<DashboardUnderstaffedStoreDto>> GetStoreStaffingAsync(
		AppDbContext db, DateOnly workDate, IReadOnlyList<int>? storeIds)
	{
		var ctx = await LoadDayContextAsync(db, workDate, storeIds);
		if (ctx == null) return [];
		return BuildStoreStaffing(ctx.Stores, ctx.Blocks);
	}

	private sealed class DashboardDayContext
	{
		public required List<Store> Stores { get; init; }
		public required List<EmpBlock> Blocks { get; init; }
		public required List<Attendance> TodayAtt { get; init; }
		public required Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> Index { get; init; }
		public required DateOnly WorkDate { get; init; }
		public required bool IsToday { get; init; }
		public required TimeOnly Now { get; init; }
	}

	private static async Task<DashboardDayContext?> LoadDayContextAsync(
		AppDbContext db, DateOnly workDate, IReadOnlyList<int>? storeIds)
	{
		List<Store> stores = await (from s in db.Stores.AsNoTracking()
			where s.IsActive
			where storeIds == null || storeIds.Contains(s.Id)
			orderby s.Name
			select s).ToListAsync();
		if (stores.Count == 0) return null;

		HashSet<int> storeIdSet = stores.Select((Store s) => s.Id).ToHashSet();
		List<ShiftRegistration> todayRegs = await (from r in db.ShiftRegistrations.AsNoTracking().Include((ShiftRegistration r) => r.Employee)
			where r.WorkDate == workDate && r.Status == "Approved" && storeIdSet.Contains(r.StoreId)
			select r).ToListAsync();
		List<Attendance> todayAtt = await (from a in db.Attendances.AsNoTracking().Include((Attendance a) => a.Employee).Include((Attendance a) => a.Store)
			where a.WorkDate == workDate && storeIdSet.Contains(a.StoreId)
			select a).ToListAsync();
		return new DashboardDayContext
		{
			Stores = stores,
			Blocks = BuildEmployeeBlocks(todayRegs),
			TodayAtt = todayAtt,
			Index = BuildAttendanceIndex(todayAtt),
			WorkDate = workDate,
			IsToday = workDate == DateOnly.FromDateTime(DateTime.Today),
			Now = TimeOnly.FromDateTime(DateTime.Now),
		};
	}

	private static List<DashboardLateArrivalDto> BuildLateArrivals(
		List<EmpBlock> blocks, List<Attendance> attList,
		Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, DateOnly workDate)
	{
		List<DashboardLateArrivalDto> list = [];
		foreach (EmpBlock block in blocks)
		{
			Attendance? attendance = FindAttForBlock(index, block, workDate) ?? FindAttForBlock(attList, block);
			if (attendance?.ActualCheckIn == null || attendance.Status != "Worked") continue;
			if (attendance.ActualCheckIn.Value <= block.Start.Add(LateGrace)) continue;
			list.Add(new DashboardLateArrivalDto
			{
				EmployeeId = block.EmployeeId,
				EmployeeName = block.EmployeeName,
				StoreId = block.StoreId,
				StoreName = block.StoreName,
				ScheduledStart = block.Start.ToString("HH:mm"),
				ActualCheckIn = attendance.ActualCheckIn.Value.ToString("HH:mm"),
			});
		}
		return list.OrderBy(x => x.ScheduledStart).ThenBy(x => x.EmployeeName).ToList();
	}

	private static List<DashboardForgotCheckoutDto> BuildForgotCheckouts(
		List<EmpBlock> blocks, List<Attendance> todayAtt, bool isToday, TimeOnly now)
	{
		List<DashboardForgotCheckoutDto> list = [];
		foreach (Attendance a in todayAtt)
		{
			if (a.ReviewStatus != "Open" || !a.ActualCheckIn.HasValue) continue;
			EmpBlock? endedBlock = blocks
				.Where(b => b.EmployeeId == a.EmployeeId && (!isToday || now > b.End))
				.OrderByDescending(b => b.End)
				.FirstOrDefault();
			if (endedBlock == null) continue;
			list.Add(new DashboardForgotCheckoutDto
			{
				EmployeeId = a.EmployeeId,
				EmployeeName = a.Employee?.FullName ?? endedBlock.EmployeeName,
				StoreId = a.StoreId,
				StoreName = a.Store?.Name ?? endedBlock.StoreName,
				CheckInTime = a.ActualCheckIn.Value.ToString("HH:mm"),
				ScheduledEnd = endedBlock.End.ToString("HH:mm"),
			});
		}
		return list.OrderBy(x => x.ScheduledEnd).ThenBy(x => x.EmployeeName).ToList();
	}

	private static List<DashboardWorkingEmployeeDto> BuildCurrentlyWorking(List<EmpBlock> blocks, List<Attendance> todayAtt) =>
		(from a in todayAtt.Where(a => a.ReviewStatus == "Open" && a.ActualCheckIn.HasValue)
		 let block = blocks.FirstOrDefault(b => b.EmployeeId == a.EmployeeId && b.StoreId == a.StoreId)
		 orderby a.ActualCheckIn
		 select new DashboardWorkingEmployeeDto
		 {
			 EmployeeId = a.EmployeeId,
			 EmployeeName = a.Employee?.FullName ?? "",
			 StoreId = a.StoreId,
			 StoreName = a.Store?.Name ?? "",
			 Since = a.ActualCheckIn!.Value.ToString("HH:mm"),
			 ScheduledEnd = block?.End.ToString("HH:mm") ?? "—",
		 }).ToList();

	private static List<DashboardUnderstaffedStoreDto> BuildStoreStaffing(List<Store> stores, List<EmpBlock> blocks) =>
		stores.Select(store =>
		{
			int required = ShiftScheduleService.GetRequiredStaff(store);
			int approved = blocks.Where(b => b.StoreId == store.Id).Select(b => b.EmployeeId).Distinct().Count();
			return new DashboardUnderstaffedStoreDto
			{
				StoreId = store.Id,
				StoreName = store.Name,
				ApprovedCount = approved,
				RequiredCount = required,
			};
		}).OrderBy(x => x.StoreName).ToList();

	private static List<DashboardUnderstaffedStoreDto> BuildUnderstaffedStores(List<Store> stores, List<EmpBlock> blocks) =>
		BuildStoreStaffing(stores, blocks).Where(s => s.ApprovedCount < s.RequiredCount).ToList();

	private static Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> BuildAttendanceIndex(IEnumerable<Attendance> attendances)
	{
		return attendances
			.GroupBy((Attendance a) => (a.EmployeeId, a.StoreId, a.WorkDate))
			.ToDictionary((IGrouping<(int EmployeeId, int StoreId, DateOnly WorkDate), Attendance> g) => g.Key, (IGrouping<(int EmployeeId, int StoreId, DateOnly WorkDate), Attendance> g) => g.ToList());
	}

	private static Dictionary<DateOnly, List<EmpBlock>> BuildBlocksByDate(IEnumerable<ShiftRegistration> shiftRegs, DateOnly from, DateOnly to)
	{
		Dictionary<DateOnly, List<EmpBlock>> dictionary = new Dictionary<DateOnly, List<EmpBlock>>();
		foreach (IGrouping<DateOnly, ShiftRegistration> item in shiftRegs.GroupBy((ShiftRegistration r) => r.WorkDate))
		{
			if (item.Key >= from && item.Key <= to)
			{
				dictionary[item.Key] = BuildEmployeeBlocks(item.ToList());
			}
		}
		return dictionary;
	}

	private static Attendance? FindAttForBlock(Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, EmpBlock block, DateOnly workDate)
	{
		if (!index.TryGetValue((block.EmployeeId, block.StoreId, workDate), out List<Attendance>? list))
		{
			return null;
		}
		return list.FirstOrDefault((Attendance a) => a.ShiftRegistrationId == block.FirstRegId || !a.ShiftRegistrationId.HasValue);
	}

	private static Attendance? FindAttForBlock(List<Attendance> list, EmpBlock block)
	{
		return list.FirstOrDefault((Attendance a) => a.EmployeeId == block.EmployeeId && a.StoreId == block.StoreId && (a.ShiftRegistrationId == block.FirstRegId || !a.ShiftRegistrationId.HasValue));
	}

	private static Attendance? FindAttIndexed(Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, int employeeId, int storeId, DateOnly workDate, Func<Attendance, bool>? match = null)
	{
		if (!index.TryGetValue((employeeId, storeId, workDate), out List<Attendance>? list))
		{
			return null;
		}
		return match == null ? list.FirstOrDefault() : list.FirstOrDefault(match);
	}

	private static List<EmpBlock> BuildEmployeeBlocks(List<ShiftRegistration> regs)
	{
		List<EmpBlock> list = new List<EmpBlock>();
		foreach (IGrouping<(int, int), ShiftRegistration> item in from r in regs
			group r by (EmployeeId: r.EmployeeId, StoreId: r.StoreId))
		{
			List<ShiftBlockMerge.Block> list2 = ShiftBlockMerge.MergeAdjacent(item.OrderBy((ShiftRegistration r) => r.StartTime));
			foreach (ShiftBlockMerge.Block b in list2)
			{
				ShiftRegistration shiftRegistration = item.First((ShiftRegistration r) => r.Id == b.FirstRegistrationId);
				list.Add(new EmpBlock
				{
					EmployeeId = shiftRegistration.EmployeeId,
					EmployeeName = (shiftRegistration.Employee?.FullName ?? ""),
					StoreId = b.StoreId,
					StoreName = b.StoreName,
					Start = b.StartTime,
					End = b.EndTime,
					FirstRegId = b.FirstRegistrationId
				});
			}
		}
		return list;
	}

	private static int CountLateToday(List<EmpBlock> blocks, List<Attendance> attList, Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, DateOnly workDate)
	{
		int num = 0;
		foreach (EmpBlock block in blocks)
		{
			Attendance? attendance = FindAttForBlock(index, block, workDate) ?? FindAttForBlock(attList, block);
			if (attendance != null && attendance.ActualCheckIn.HasValue && !(attendance.Status != "Worked") && attendance.ActualCheckIn.Value > block.Start.Add(LateGrace))
			{
				num++;
			}
		}
		return num;
	}

	private static List<DashboardMissingCheckInDto> BuildMissingCheckIn(List<EmpBlock> blocks, List<Attendance> attList, Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, DateOnly workDate, bool isToday, TimeOnly now)
	{
		List<DashboardMissingCheckInDto> list = new List<DashboardMissingCheckInDto>();
		foreach (EmpBlock block in blocks)
		{
			if (FindAttForBlock(index, block, workDate) == null && FindAttForBlock(attList, block) == null && (!isToday || !(now < block.Start.Add(MissingGrace))))
			{
				list.Add(new DashboardMissingCheckInDto
				{
					EmployeeId = block.EmployeeId,
					EmployeeName = block.EmployeeName,
					StoreId = block.StoreId,
					StoreName = block.StoreName,
					ScheduledStart = block.Start.ToString("HH:mm"),
					ScheduledEnd = block.End.ToString("HH:mm")
				});
			}
		}
		return (from x in list
			orderby x.ScheduledStart, x.EmployeeName
			select x).ToList();
	}

	private static List<DashboardShiftBlockDto> BuildTimeline(List<EmpBlock> blocks, List<Attendance> attList, Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, DateOnly workDate)
	{
		return (from b in blocks
			group b by (Start: b.Start, End: b.End) into g
			orderby g.Key.Start
			select new DashboardShiftBlockDto
			{
				Start = g.Key.Start.ToString("HH:mm"),
				End = g.Key.End.ToString("HH:mm"),
				ScheduledCount = g.Count(),
				CheckedInCount = g.Count((EmpBlock b) => FindAttForBlock(index, b, workDate) != null || FindAttForBlock(attList, b) != null)
			}).ToList();
	}

	private static DashboardLaborDto BuildLabor(List<Store> stores, List<ShiftRegistration> todayRegs, List<Attendance> todayAtt, List<DayLaborSummaryDto> laborToday)
	{
		int num = stores.Sum((Store s) => ShiftScheduleService.GetRequiredStaff(s));
		int num2 = todayRegs.Select((ShiftRegistration r) => r.EmployeeId).Distinct().Count();
		decimal d = todayAtt.Where((Attendance a) => a.ReviewStatus == "Confirmed" && a.Status == "Worked").Sum((Attendance a) => EstimateAttPay(a));
		return new DashboardLaborDto
		{
			EstimatedPay = laborToday.Sum((DayLaborSummaryDto x) => x.EmployeeEstPay + x.ManagerEstPay),
			ConfirmedPay = Math.Round(d, 0),
			OvertimeHours = 0m,
			RequiredStaff = num,
			ApprovedStaff = num2,
			StaffingFulfillmentPct = ((num > 0) ? Math.Round((decimal)num2 / (decimal)num * 100m, 1) : 0m)
		};
	}

	private static decimal EstimateAttPay(Attendance a)
	{
		if (a.Status != "Worked")
		{
			return 0m;
		}
		// WorkedHours đã gồm cả phần OT — không cộng thêm OvertimeHours.
		decimal hours = a.WorkedHours;
		if (hours <= 0m)
		{
			return 0m;
		}
		SalaryCoefficient salaryCoefficient = (from sc in a.Employee?.SalaryCoefficients?.Where((SalaryCoefficient sc) => sc.EffectiveFrom <= a.WorkDate)
			orderby sc.EffectiveFrom descending, sc.CreatedAt descending
			select sc).FirstOrDefault();
		if (salaryCoefficient == null)
		{
			return 0m;
		}
		if (string.Equals(salaryCoefficient.SalaryType, "Monthly", StringComparison.OrdinalIgnoreCase))
		{
			decimal hoursPerCong = a.Store?.StandardWorkHoursPerDay > 0m ? a.Store.StandardWorkHoursPerDay : 8m;
			decimal standardCong = PayrollRules.GetStandardWorkDaysInMonth(a.WorkDate.Year, a.WorkDate.Month);
			decimal dailyRate = salaryCoefficient.BaseSalaryPerHour / standardCong;
			return Math.Round(dailyRate * (hours / hoursPerCong) * salaryCoefficient.Coefficient, 0);
		}
		return Math.Round(hours * salaryCoefficient.BaseSalaryPerHour * salaryCoefficient.Coefficient, 0);
	}

	private static List<DashboardAlertItemDto> BuildAlerts(List<EmpBlock> blocks, List<Attendance> todayAtt, List<Store> stores, List<ShiftRegistration> todayRegs, bool isToday, TimeOnly now, Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, DateOnly workDate)
	{
		List<DashboardAlertItemDto> list = new List<DashboardAlertItemDto>();
		int num = blocks.Count((EmpBlock b) => FindAttForBlock(index, b, workDate) == null && (!isToday || now >= b.Start.Add(MissingGrace)));
		if (num > 0)
		{
			list.Add(new DashboardAlertItemDto
			{
				Level = "warning",
				Action = "missing_checkin",
				Message = $"{num} NV có ca nhưng chưa check-in"
			});
		}
		int num2 = todayAtt.Count((Attendance a) => a.ReviewStatus == "Open" && blocks.Any((EmpBlock b) => b.EmployeeId == a.EmployeeId && isToday && now > b.End));
		if (num2 > 0)
		{
			list.Add(new DashboardAlertItemDto
			{
				Level = "warning",
				Action = "forgot_checkout",
				Message = $"{num2} NV quên checkout (qua giờ ca)"
			});
		}
		int num3 = todayAtt.Count((Attendance a) => a.ReviewStatus == "PendingReview");
		if (num3 > 0)
		{
			list.Add(new DashboardAlertItemDto
			{
				Level = "info",
				Action = "pending_review",
				Message = $"{num3} ca chờ QL xác nhận giờ"
			});
		}
		int num4 = todayAtt.Count((Attendance a) => a.FlaggedForReview);
		if (num4 > 0)
		{
			list.Add(new DashboardAlertItemDto
			{
				Level = "problem",
				Action = "flagged",
				Message = $"{num4} bản ghi bị cờ cảnh báo (sửa giờ nhiều)"
			});
		}
		foreach (Store store in stores)
		{
			int requiredStaff = ShiftScheduleService.GetRequiredStaff(store);
			int num5 = (from r in todayRegs
				where r.StoreId == store.Id
				select r.EmployeeId).Distinct().Count();
			if (num5 < requiredStaff)
			{
				list.Add(new DashboardAlertItemDto
				{
					Level = "warning",
					StoreId = store.Id,
					StoreName = store.Name,
					Action = "understaffed",
					Message = $"Thiếu nhân sự ({num5}/{requiredStaff} NV)"
				});
			}
		}
		if (list.Count == 0)
		{
			list.Add(new DashboardAlertItemDto
			{
				Level = "ok",
				Message = "Không có cảnh báo bất thường hôm nay"
			});
		}
		return list;
	}

	private static List<DashboardDayTrendDto> Build7DayTrend(DateOnly from, DateOnly to, Dictionary<DateOnly, List<EmpBlock>> blocksByDate, List<Attendance> attendances, Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, Dictionary<string, List<DayLaborSummaryDto>> laborByDate)
	{
		Dictionary<DateOnly, List<Attendance>> attByDate = attendances.GroupBy((Attendance a) => a.WorkDate).ToDictionary((IGrouping<DateOnly, Attendance> g) => g.Key, (IGrouping<DateOnly, Attendance> g) => g.ToList());
		List<DashboardDayTrendDto> list = new List<DashboardDayTrendDto>();
		DateOnly day = from;
		while (day <= to)
		{
			List<EmpBlock> list2 = blocksByDate.GetValueOrDefault(day) ?? new List<EmpBlock>();
			List<Attendance> list3 = attByDate.GetValueOrDefault(day) ?? new List<Attendance>();
			int num = 0;
			int num2 = 0;
			foreach (EmpBlock item in list2)
			{
				Attendance? attendance = FindAttForBlock(index, item, day);
				if (attendance != null && !(attendance.Status == "Absent"))
				{
					num++;
					if (attendance.ActualCheckIn.HasValue && attendance.ActualCheckIn.Value > item.Start.Add(LateGrace))
					{
						num2++;
					}
				}
			}
			string dayKey = day.ToString("yyyy-MM-dd");
			List<DayLaborSummaryDto> laborDay = laborByDate.GetValueOrDefault(dayKey) ?? new List<DayLaborSummaryDto>();
			decimal estimatedPay = laborDay.Sum((DayLaborSummaryDto x) => x.EmployeeEstPay + x.ManagerEstPay);
			decimal confirmedPay = list3
				.Where((Attendance a) => a.ReviewStatus == "Confirmed" && a.Status == "Worked")
				.Sum(EstimateAttPay);
			list.Add(new DashboardDayTrendDto
			{
				Date = dayKey,
				Scheduled = list2.Count,
				Present = num,
				Absent = list3.Count((Attendance a) => a.Status == "Absent" && a.ReviewStatus == "Confirmed"),
				Late = num2,
				EstimatedPay = Math.Round(estimatedPay, 0),
				ConfirmedPay = Math.Round(confirmedPay, 0),
				OvertimeHours = 0m
			});
			day = day.AddDays(1);
		}
		return list;
	}

	private static List<DashboardEmployeeRankDto> BuildTopDiligent(Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> attendanceIndex, List<ShiftRegistration> shiftRegs, DateOnly from, DateOnly to)
	{
		Dictionary<int, (string Name, int OnTime, int Total)> dictionary = new();
		foreach (IGrouping<(int, DateOnly, int), ShiftRegistration> item in from r in shiftRegs
			where r.WorkDate >= @from && r.WorkDate <= to
			group r by (EmployeeId: r.EmployeeId, WorkDate: r.WorkDate, StoreId: r.StoreId))
		{
			List<ShiftBlockMerge.Block> list = ShiftBlockMerge.MergeAdjacent(item.OrderBy((ShiftRegistration r) => r.StartTime));
			foreach (ShiftBlockMerge.Block block in list)
			{
				ShiftRegistration anchor = item.First((ShiftRegistration r) => r.Id == block.FirstRegistrationId);
				Attendance? attendance = FindAttIndexed(attendanceIndex, anchor.EmployeeId, block.StoreId, anchor.WorkDate, (Attendance a) => a.Status == "Worked" && a.ReviewStatus == "Confirmed");
				if (attendance != null)
				{
					if (!dictionary.ContainsKey(anchor.EmployeeId))
					{
						dictionary[anchor.EmployeeId] = (anchor.Employee?.FullName ?? "", 0, 0);
					}
					(string Name, int OnTime, int Total) tuple = dictionary[anchor.EmployeeId];
					tuple.Total++;
					if (attendance.ActualCheckIn.HasValue && attendance.ActualCheckIn.Value <= block.StartTime.Add(LateGrace))
					{
						tuple.OnTime++;
					}
					dictionary[anchor.EmployeeId] = tuple;
				}
			}
		}
		return (from x in (from x in dictionary
				where x.Value.Total >= 2
				orderby (double)x.Value.OnTime / (double)x.Value.Total descending, x.Value.Total descending
				select x).Take(5)
			select new DashboardEmployeeRankDto
			{
				EmployeeId = x.Key,
				EmployeeName = x.Value.Name,
				Count = x.Value.OnTime,
				Label = $"{x.Value.OnTime}/{x.Value.Total} đúng giờ"
			}).ToList();
	}

	private static List<DashboardEmployeeRankDto> BuildTopViolations(Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> attendanceIndex, List<ShiftRegistration> shiftRegs, DateOnly from, DateOnly to)
	{
		Dictionary<int, (string Name, int Count)> violations = new Dictionary<int, (string, int)>();
		foreach (IGrouping<(int, DateOnly, int), ShiftRegistration> item in from r in shiftRegs
			where r.WorkDate >= @from && r.WorkDate <= to
			group r by (EmployeeId: r.EmployeeId, WorkDate: r.WorkDate, StoreId: r.StoreId))
		{
			List<ShiftBlockMerge.Block> list = ShiftBlockMerge.MergeAdjacent(item.OrderBy((ShiftRegistration r) => r.StartTime));
			foreach (ShiftBlockMerge.Block block in list)
			{
				ShiftRegistration anchor = item.First((ShiftRegistration r) => r.Id == block.FirstRegistrationId);
				Attendance? attendance = FindAttIndexed(attendanceIndex, anchor.EmployeeId, block.StoreId, anchor.WorkDate);
				if (attendance == null && anchor.WorkDate < DateOnly.FromDateTime(DateTime.Today))
				{
					Add(anchor.EmployeeId, anchor.Employee?.FullName ?? "");
				}
				else if (attendance?.Status == "Absent")
				{
					Add(attendance.EmployeeId, attendance.Employee?.FullName ?? "");
				}
				else if (attendance != null && attendance.ActualCheckIn.HasValue && attendance.ActualCheckIn > block.StartTime.Add(LateGrace))
				{
					Add(attendance.EmployeeId, attendance.Employee?.FullName ?? "");
				}
				if (attendance != null && attendance.FlaggedForReview)
				{
					Add(attendance.EmployeeId, attendance.Employee?.FullName ?? "");
				}
			}
		}
		return violations.OrderByDescending(x => x.Value.Count).Take(5)
			.Select(x => new DashboardEmployeeRankDto
			{
				EmployeeId = x.Key,
				EmployeeName = x.Value.Name,
				Count = x.Value.Count,
				Label = $"{x.Value.Count} lần"
			}).ToList();
		void Add(int empId, string name, int n = 1)
		{
			if (!violations.ContainsKey(empId))
			{
				violations[empId] = (name, 0);
			}
			(string, int) tuple = violations[empId];
			violations[empId] = (tuple.Item1, tuple.Item2 + n);
		}
	}

	private static StoreAttendanceScoreDto BuildStoreScore(DateOnly from, DateOnly to, List<ShiftRegistration> shiftRegs, Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> attendanceIndex, List<Store> stores, HashSet<int> storeIdSet)
	{
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		decimal num6 = default(decimal);
		foreach (IGrouping<(int, DateOnly, int), ShiftRegistration> item in from r in shiftRegs
			where r.WorkDate >= @from && r.WorkDate <= to
			group r by (EmployeeId: r.EmployeeId, WorkDate: r.WorkDate, StoreId: r.StoreId))
		{
			List<ShiftBlockMerge.Block> list = ShiftBlockMerge.MergeAdjacent(item.OrderBy((ShiftRegistration r) => r.StartTime));
			foreach (ShiftBlockMerge.Block block in list)
			{
				num++;
				ShiftRegistration anchor = item.First((ShiftRegistration r) => r.Id == block.FirstRegistrationId);
				Attendance? attendance = FindAttIndexed(attendanceIndex, anchor.EmployeeId, block.StoreId, anchor.WorkDate);
				if (attendance == null)
				{
					continue;
				}
				if (attendance.Status == "Absent")
				{
					num3++;
				}
				else if (!(attendance.Status != "Worked"))
				{
					num4++;
					num6 += attendance.WorkedHours;
					if (attendance.ActualCheckIn.HasValue && attendance.ActualCheckIn.Value <= block.StartTime.Add(LateGrace))
					{
						num2++;
					}
				}
			}
		}
		List<DayStaffingSummaryDto> list2 = (from s in ShiftScheduleService.BuildStaffingSummaries(shiftRegs.Where((ShiftRegistration r) => r.WorkDate >= @from && r.WorkDate <= to).ToList(), stores, @from, to)
			where storeIdSet.Contains(s.StoreId) && s.Required > 0
			select s).ToList();
		decimal num7 = ((list2.Count > 0) ? list2.Average((DayStaffingSummaryDto s) => Math.Min(100m, (decimal)s.ApprovedCount / (decimal)s.Required * 100m)) : 100m);
		decimal num8 = ((num4 > 0) ? ((decimal)num2 / (decimal)num4 * 100m) : 100m);
		decimal num9 = ((num > 0) ? ((decimal)num3 / (decimal)num * 100m) : 0m);
		decimal num10 = 0m;
		int value = (int)Math.Round(num8 * 0.40m + num7 * 0.35m + Math.Max(0m, 100m - num9 * 3m) * 0.25m);
		value = Math.Clamp(value, 0, 100);
		return new StoreAttendanceScoreDto
		{
			Score = value,
			OnTimeRate = Math.Round(num8, 1),
			StaffingRate = Math.Round(num7, 1),
			OvertimeRate = Math.Round(num10, 1),
			AbsenceRate = Math.Round(num9, 1)
		};
	}

	private static List<DashboardStoreStatusDto> BuildStoreStatus(List<Store> stores, List<EmpBlock> todayBlocks, List<Attendance> todayAtt, bool isToday, TimeOnly now, Dictionary<(int EmployeeId, int StoreId, DateOnly WorkDate), List<Attendance>> index, DateOnly workDate, List<DayLaborSummaryDto> laborToday)
	{
		Dictionary<int, decimal> estimatedByStore = laborToday
			.GroupBy(x => x.StoreId)
			.ToDictionary(g => g.Key, g => g.Sum(x => x.EmployeeEstPay + x.ManagerEstPay));
		List<DashboardStoreStatusDto> rows = new List<DashboardStoreStatusDto>();
		foreach (Store store in stores)
		{
			List<EmpBlock> blocks = todayBlocks.Where((EmpBlock b) => b.StoreId == store.Id).ToList();
			int scheduled = blocks.Select((EmpBlock b) => b.EmployeeId).Distinct().Count();
			int checkedIn = 0;
			int late = 0;
			int missing = 0;
			foreach (EmpBlock block in blocks)
			{
				Attendance? att = FindAttForBlock(index, block, workDate) ?? FindAttForBlock(todayAtt, block);
				if (att != null && att.Status == "Worked")
				{
					checkedIn++;
					if (att.ActualCheckIn.HasValue && att.ActualCheckIn.Value > block.Start.Add(LateGrace))
					{
						late++;
					}
				}
				else if (!isToday || now >= block.Start.Add(MissingGrace))
				{
					missing++;
				}
			}
			int absent = todayAtt.Count((Attendance a) => a.StoreId == store.Id && a.Status == "Absent" && a.ReviewStatus == "Confirmed");
			// Giờ thực tế: cùng điều kiện với ActualLaborCost (Confirmed + có giờ ra). Không tách OT.
			decimal workedHours = Math.Round(todayAtt.Where((Attendance a) => a.StoreId == store.Id && a.Status == "Worked" && a.ReviewStatus == "Confirmed" && a.CheckOut != null).Sum((Attendance a) => a.WorkedHours), 1);
			int required = ShiftScheduleService.GetRequiredStaff(store);
			decimal attendanceRate = scheduled > 0 ? (decimal)checkedIn / (decimal)scheduled * 100m : 100m;
			decimal staffingRate = required > 0 ? Math.Min(100m, (decimal)scheduled / (decimal)required * 100m) : 100m;
			decimal punctualRate = checkedIn > 0 ? Math.Max(0m, (decimal)(checkedIn - late) / (decimal)checkedIn * 100m) : 100m;
			int score = (int)Math.Round(attendanceRate * 0.45m + staffingRate * 0.35m + punctualRate * 0.20m);
			decimal estimatedLabor = estimatedByStore.GetValueOrDefault(store.Id);
			decimal actualLabor = Math.Round(todayAtt
				.Where(a => a.StoreId == store.Id && a.ReviewStatus == "Confirmed" && a.Status == "Worked")
				.Sum(EstimateAttPay), 0);
			rows.Add(new DashboardStoreStatusDto
			{
				StoreId = store.Id,
				StoreName = store.Name,
				Scheduled = scheduled,
				CheckedIn = checkedIn,
				Late = late,
				Absent = absent,
				Missing = missing,
				OvertimeHours = 0m,
				WorkedHours = workedHours,
				EstimatedLaborCost = estimatedLabor,
				ActualLaborCost = actualLabor,
				Score = Math.Clamp(score, 0, 100)
			});
		}
		return rows.OrderByDescending((DashboardStoreStatusDto x) => x.Score).ThenBy((DashboardStoreStatusDto x) => x.StoreName).ToList();
	}
}
