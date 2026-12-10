using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

public static class AutoScheduleService
{
	/// <summary>
	/// Pure simulation / draft preview of auto-scheduling.
	/// Does NOT modify EF change tracker, does NOT call SaveChangesAsync, and leaves DB untouched.
	/// </summary>
	public static async Task<AutoScheduleDraftResult> PreviewDraftAsync(
		AppDbContext db,
		int storeId,
		DateOnly dateFrom,
		DateOnly dateTo,
		int reviewerUserId)
	{
		var draft = new AutoScheduleDraftResult
		{
			StoreId = storeId,
			DateFrom = dateFrom.ToString("yyyy-MM-dd"),
			DateTo = dateTo.ToString("yyyy-MM-dd")
		};

		var store = await db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId);
		draft.StoreName = store?.Name ?? $"Cửa hàng #{storeId}";

		int targetStaffPerSlot = store?.RequiredStaffPerDay != null && store.RequiredStaffPerDay > 0
			? (int)Math.Ceiling(store.RequiredStaffPerDay / 2.0)
			: 2;

		var rawList = await (from r in db.ShiftRegistrations.AsNoTracking().Include(r => r.Employee)
			where r.StoreId == storeId && r.WorkDate >= dateFrom && r.WorkDate <= dateTo && (r.Status == "Pending" || r.Status == "Approved")
			orderby r.WorkDate, r.CreatedAt, r.Id
			select r).ToListAsync();

		draft.TotalRegistrations = rawList.Count;
		if (rawList.Count == 0)
		{
			draft.SummaryMessage = "Khoảng thời gian này chưa có đăng ký ca nào.";
			return draft;
		}

		// Pre-fetch cross-store approved shifts to detect cross-store double-bookings
		var employeeIds = rawList.Select(r => r.EmployeeId).Distinct().ToList();
		var crossStoreApproved = await (from r in db.ShiftRegistrations.AsNoTracking().Include(r => r.Store)
			where employeeIds.Contains(r.EmployeeId)
				&& r.StoreId != storeId
				&& r.WorkDate >= dateFrom
				&& r.WorkDate <= dateTo
				&& r.Status == "Approved"
			select r).ToListAsync();

		var day = dateFrom;
		while (day <= dateTo)
		{
			var currentDay = day;
			var dayRegs = rawList.Where(r => r.WorkDate == currentDay).ToList();

			var morningSlot = new AutoScheduleSlotDraftItem
			{
				WorkDate = currentDay.ToString("yyyy-MM-dd"),
				SlotLabel = ShiftSlotRules.Morning.Label,
				StartTime = ShiftSlotRules.Morning.Start.ToString("HH:mm"),
				EndTime = ShiftSlotRules.Morning.End.ToString("HH:mm"),
				RequiredStaff = targetStaffPerSlot
			};

			var afternoonSlot = new AutoScheduleSlotDraftItem
			{
				WorkDate = currentDay.ToString("yyyy-MM-dd"),
				SlotLabel = ShiftSlotRules.Afternoon.Label,
				StartTime = ShiftSlotRules.Afternoon.Start.ToString("HH:mm"),
				EndTime = ShiftSlotRules.Afternoon.End.ToString("HH:mm"),
				RequiredStaff = targetStaffPerSlot
			};

			var assignedEmployeeIdsToday = new HashSet<int>();
			var morningAssignedEmpIds = new HashSet<int>();
			var afternoonAssignedEmpIds = new HashSet<int>();

			foreach (var reg in dayRegs)
			{
				var empName = reg.Employee?.FullName ?? $"NV #{reg.EmployeeId}";

				// 1. Check if employee already assigned for today
				if (assignedEmployeeIdsToday.Contains(reg.EmployeeId))
				{
					draft.Unassigned.Add(new AutoScheduleUnassignedItem
					{
						RegistrationId = reg.Id,
						EmployeeId = reg.EmployeeId,
						EmployeeName = empName,
						WorkDate = currentDay.ToString("yyyy-MM-dd"),
						RequestedTime = $"{reg.StartTime:HH:mm}–{reg.EndTime:HH:mm}",
						Reason = "Đã được xếp vào một ca khác trong ngày."
					});
					draft.ProposedRejectedCount++;
					continue;
				}

				// 2. Classify registration preference
				var pref = ShiftSlotRules.ClassifyRegistration(reg.StartTime, reg.EndTime);
				var slotsToTry = SlotsToTry(pref, morningAssignedEmpIds.Count, afternoonAssignedEmpIds.Count);

				bool assigned = false;
				foreach (var targetPref in slotsToTry)
				{
					var slotDef = targetPref == ShiftSlotRules.SlotPreference.Morning
						? ShiftSlotRules.Morning
						: ShiftSlotRules.Afternoon;

					var targetSlot = targetPref == ShiftSlotRules.SlotPreference.Morning
						? morningSlot
						: afternoonSlot;

					var targetSet = targetPref == ShiftSlotRules.SlotPreference.Morning
						? morningAssignedEmpIds
						: afternoonAssignedEmpIds;

					// Capacity limit: max 4 per slot
					if (targetSet.Count >= ShiftScheduleService.MaxStaffPerSlot)
					{
						continue;
					}

					// Cross-store conflict check
					var crossConflict = crossStoreApproved.FirstOrDefault(c =>
						c.EmployeeId == reg.EmployeeId
						&& c.WorkDate == currentDay
						&& ShiftSlotRules.Overlaps(slotDef.Start, slotDef.End, c.StartTime, c.EndTime));

					if (crossConflict != null)
					{
						draft.Unassigned.Add(new AutoScheduleUnassignedItem
						{
							RegistrationId = reg.Id,
							EmployeeId = reg.EmployeeId,
							EmployeeName = empName,
							WorkDate = currentDay.ToString("yyyy-MM-dd"),
							RequestedTime = $"{reg.StartTime:HH:mm}–{reg.EndTime:HH:mm}",
							Reason = $"Trùng giờ với ca đã duyệt tại {crossConflict.Store?.Name ?? "cửa hàng khác"} ({crossConflict.StartTime:HH:mm}–{crossConflict.EndTime:HH:mm})."
						});
						assigned = true; // handled as unassigned conflict
						draft.ProposedRejectedCount++;
						break;
					}

					// Assign to slot
					targetSet.Add(reg.EmployeeId);
					assignedEmployeeIdsToday.Add(reg.EmployeeId);
					targetSlot.AssignedEmployees.Add(new AutoScheduleEmployeeAssignment
					{
						RegistrationId = reg.Id,
						EmployeeId = reg.EmployeeId,
						EmployeeName = empName,
						Role = "Nhân viên",
						Reason = $"Đăng ký phù hợp {slotDef.Label} ({slotDef.Start:HH:mm}–{slotDef.End:HH:mm})"
					});
					targetSlot.AllocatedStaffCount = targetSet.Count;
					draft.ProposedApprovedCount++;
					assigned = true;
					break;
				}

				if (!assigned)
				{
					draft.Unassigned.Add(new AutoScheduleUnassignedItem
					{
						RegistrationId = reg.Id,
						EmployeeId = reg.EmployeeId,
						EmployeeName = empName,
						WorkDate = currentDay.ToString("yyyy-MM-dd"),
						RequestedTime = $"{reg.StartTime:HH:mm}–{reg.EndTime:HH:mm}",
						Reason = "Các ca phù hợp đã đủ tối đa 4 nhân viên."
					});
					draft.ProposedRejectedCount++;
				}
			}

			morningSlot.AllocatedStaffCount = morningSlot.AssignedEmployees.Count;
			afternoonSlot.AllocatedStaffCount = afternoonSlot.AssignedEmployees.Count;

			if (morningSlot.IsUnderstaffed)
			{
				draft.TotalUnderstaffedSlots++;
				draft.Warnings.Add($"Ngày {currentDay:yyyy-MM-dd} {morningSlot.SlotLabel}: Cần {morningSlot.RequiredStaff} NV nhưng chỉ có {morningSlot.AllocatedStaffCount} NV (thiếu {morningSlot.Shortfall} NV).");
			}

			if (afternoonSlot.IsUnderstaffed)
			{
				draft.TotalUnderstaffedSlots++;
				draft.Warnings.Add($"Ngày {currentDay:yyyy-MM-dd} {afternoonSlot.SlotLabel}: Cần {afternoonSlot.RequiredStaff} NV nhưng chỉ có {afternoonSlot.AllocatedStaffCount} NV (thiếu {afternoonSlot.Shortfall} NV).");
			}

			draft.Slots.Add(morningSlot);
			draft.Slots.Add(afternoonSlot);

			day = day.AddDays(1);
		}

		draft.SummaryMessage = $"Dự thảo xếp {draft.ProposedApprovedCount} ca, từ chối/vượt tải {draft.ProposedRejectedCount} ca. " +
			(draft.TotalUnderstaffedSlots > 0
				? $"Phát hiện {draft.TotalUnderstaffedSlots} khung giờ thiếu nhân sự so với chỉ tiêu."
				: "Tất cả các khung giờ đạt chỉ tiêu nhân sự tối thiểu.");

		return draft;
	}

	public static async Task<AutoScheduleResult> RunAsync(AppDbContext db, int storeId, DateOnly dateFrom, DateOnly dateTo, int reviewerUserId)
	{
		AutoScheduleResult result = new AutoScheduleResult();
		List<ShiftRegistration> list = await (from r in db.ShiftRegistrations
			where r.StoreId == storeId && r.WorkDate >= dateFrom && r.WorkDate <= dateTo && (r.Status == "Pending" || r.Status == "Approved")
			orderby r.WorkDate, r.CreatedAt
			select r).ToListAsync();
		if (list.Count == 0)
		{
			result.Message = "Tuần này chưa có đăng ký ca nào.";
			return result;
		}

		// Pre-fetch cross-store approved shifts to prevent cross-store conflicts
		var employeeIds = list.Select(r => r.EmployeeId).Distinct().ToList();
		var crossStoreApproved = await (from r in db.ShiftRegistrations.AsNoTracking().Include(r => r.Store)
			where employeeIds.Contains(r.EmployeeId)
				&& r.StoreId != storeId
				&& r.WorkDate >= dateFrom
				&& r.WorkDate <= dateTo
				&& r.Status == "Approved"
			select r).ToListAsync();

		foreach (ShiftRegistration item in list.Where((ShiftRegistration r) => r.Status == "Approved"))
		{
			item.Status = "Pending";
			item.ReviewedBy = null;
			item.ReviewedAt = null;
			item.RejectReason = null;
			result.ResetCount++;
		}
		result.PendingFound = list.Count;
		DateOnly day = dateFrom;
		while (day <= dateTo)
		{
			ProcessDay(list.Where((ShiftRegistration r) => r.WorkDate == day).ToList(), crossStoreApproved, reviewerUserId, result);
			day = day.AddDays(1);
		}
		await db.SaveChangesAsync();
		result.Message = BuildMessage(result);
		return result;
	}

	private static void ProcessDay(List<ShiftRegistration> dayRegs, List<ShiftRegistration> crossStoreApproved, int reviewerUserId, AutoScheduleResult result)
	{
		HashSet<int> hashSet = new HashSet<int>();
		HashSet<int> hashSet2 = new HashSet<int>();
		foreach (ShiftRegistration item in from r in dayRegs
			where r.Status == "Pending"
			orderby r.CreatedAt
			select r)
		{
			ShiftSlotRules.SlotPreference pref = ShiftSlotRules.ClassifyRegistration(item.StartTime, item.EndTime);
			List<ShiftSlotRules.SlotPreference> list = SlotsToTry(pref, hashSet.Count, hashSet2.Count);
			bool flag = false;
			foreach (ShiftSlotRules.SlotPreference item2 in list)
			{
				if (TryApproveToSlot(dayRegs, crossStoreApproved, item, item2, hashSet, hashSet2, reviewerUserId, result))
				{
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				result.SkippedCapacity++;
			}
		}
		foreach (ShiftRegistration item3 in dayRegs.Where((ShiftRegistration r) => r.Status == "Pending"))
		{
			item3.Status = "Rejected";
			item3.RejectReason = string.IsNullOrWhiteSpace(item3.RejectReason) ? "Tự xếp lịch: ca đã đủ hoặc trùng lịch" : item3.RejectReason;
			item3.ReviewedBy = reviewerUserId;
			item3.ReviewedAt = DateTime.UtcNow;
			result.RejectedCount++;
		}
	}

	private static List<ShiftSlotRules.SlotPreference> SlotsToTry(ShiftSlotRules.SlotPreference pref, int morningCount, int afternoonCount)
	{
		switch (pref)
		{
		case ShiftSlotRules.SlotPreference.Morning:
		{
			int num = 1;
			List<ShiftSlotRules.SlotPreference> list4 = new List<ShiftSlotRules.SlotPreference>(num);
			CollectionsMarshal.SetCount(list4, num);
			CollectionsMarshal.AsSpan(list4)[0] = ShiftSlotRules.SlotPreference.Morning;
			return list4;
		}
		case ShiftSlotRules.SlotPreference.Afternoon:
		{
			int num = 1;
			List<ShiftSlotRules.SlotPreference> list3 = new List<ShiftSlotRules.SlotPreference>(num);
			CollectionsMarshal.SetCount(list3, num);
			CollectionsMarshal.AsSpan(list3)[0] = ShiftSlotRules.SlotPreference.Afternoon;
			return list3;
		}
		default:
		{
			int num;
			if (morningCount <= afternoonCount && morningCount < 4)
			{
				num = 2;
				List<ShiftSlotRules.SlotPreference> list = new List<ShiftSlotRules.SlotPreference>(num);
				CollectionsMarshal.SetCount(list, num);
				Span<ShiftSlotRules.SlotPreference> span = CollectionsMarshal.AsSpan(list);
				span[0] = ShiftSlotRules.SlotPreference.Morning;
				span[1] = ShiftSlotRules.SlotPreference.Afternoon;
				return list;
			}
			num = 2;
			List<ShiftSlotRules.SlotPreference> list2 = new List<ShiftSlotRules.SlotPreference>(num);
			CollectionsMarshal.SetCount(list2, num);
			Span<ShiftSlotRules.SlotPreference> span2 = CollectionsMarshal.AsSpan(list2);
			span2[0] = ShiftSlotRules.SlotPreference.Afternoon;
			span2[1] = ShiftSlotRules.SlotPreference.Morning;
			return list2;
		}
		}
	}

	private static bool TryApproveToSlot(
		List<ShiftRegistration> dayRegs,
		List<ShiftRegistration> crossStoreApproved,
		ShiftRegistration reg,
		ShiftSlotRules.SlotPreference slotPref,
		HashSet<int> morningEmployees,
		HashSet<int> afternoonEmployees,
		int reviewerUserId,
		AutoScheduleResult result)
	{
		if (reg.Status != "Pending")
		{
			return false;
		}
		(TimeOnly, TimeOnly, string) tuple = ((slotPref == ShiftSlotRules.SlotPreference.Morning) ? ShiftSlotRules.Morning : ShiftSlotRules.Afternoon);
		HashSet<int> hashSet = ((slotPref == ShiftSlotRules.SlotPreference.Morning) ? morningEmployees : afternoonEmployees);
		if (hashSet.Count >= ShiftScheduleService.MaxStaffPerSlot)
		{
			return false;
		}
		if (hashSet.Contains(reg.EmployeeId))
		{
			return false;
		}
		if (dayRegs.Any((ShiftRegistration r) => r.Id != reg.Id && r.EmployeeId == reg.EmployeeId && r.Status == "Approved"))
		{
			return false;
		}

		// Cross-store conflict check
		var crossConflict = crossStoreApproved.FirstOrDefault(c =>
			c.EmployeeId == reg.EmployeeId
			&& c.WorkDate == reg.WorkDate
			&& ShiftSlotRules.Overlaps(tuple.Item1, tuple.Item2, c.StartTime, c.EndTime));

		if (crossConflict != null)
		{
			reg.RejectReason = $"Trùng giờ với ca tại {crossConflict.Store?.Name ?? "cửa hàng khác"} ({crossConflict.StartTime:HH:mm}–{crossConflict.EndTime:HH:mm})";
			result.SkippedConflict++;
			return false;
		}

		reg.StartTime = tuple.Item1;
		reg.EndTime = tuple.Item2;
		if (HasApprovedTimeConflict(dayRegs, reg))
		{
			result.SkippedConflict++;
			return false;
		}
		reg.Status = "Approved";
		reg.ReviewedBy = reviewerUserId;
		reg.ReviewedAt = DateTime.UtcNow;
		reg.RejectReason = null;
		hashSet.Add(reg.EmployeeId);
		result.ApprovedCount++;
		result.ApprovedDetails.Add(new AutoScheduleApprovedItem
		{
			RegistrationId = reg.Id,
			WorkDate = reg.WorkDate.ToString("yyyy-MM-dd"),
			SlotLabel = tuple.Item3,
			StartTime = reg.StartTime.ToString("HH:mm"),
			EndTime = reg.EndTime.ToString("HH:mm")
		});
		return true;
	}

	private static bool HasApprovedTimeConflict(List<ShiftRegistration> dayRegs, ShiftRegistration reg)
	{
		return dayRegs.Any((ShiftRegistration r) => r.Id != reg.Id && r.EmployeeId == reg.EmployeeId && r.Status == "Approved" && r.StartTime < reg.EndTime && reg.StartTime < r.EndTime);
	}

	private static string BuildMessage(AutoScheduleResult result)
	{
		List<string> list = new List<string>();
		if (result.ResetCount > 0)
		{
			list.Add($"Reset {result.ResetCount} ca");
		}
		if (result.ApprovedCount > 0)
		{
			list.Add($"xếp {result.ApprovedCount} ca (≤4 NV/ca, cân bằng sáng/chiều)");
		}
		if (result.RejectedCount > 0)
		{
			list.Add($"từ chối {result.RejectedCount} ca dư");
		}
		if (result.SkippedConflict > 0)
		{
			list.Add($"{result.SkippedConflict} trùng lịch");
		}
		if (list.Count <= 0)
		{
			return "Không có đăng ký ca trong tuần.";
		}
		return string.Join(", ", list) + ".";
	}
}
