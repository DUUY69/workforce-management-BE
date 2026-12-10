using System;
using System.Collections.Generic;
using System.Linq;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

/// <summary>Quy tắc tính công chuẩn theo tháng và lương ngày lễ cho Quản lý.</summary>
public static class PayrollRules
{
	/// <summary>Số ngày công chuẩn trong tháng = tổng số ngày trong tháng - số ngày Chủ nhật.</summary>
	public static int GetStandardWorkDaysInMonth(int year, int month)
	{
		if (year < 1 || month < 1 || month > 12)
		{
			return 26;
		}
		int daysInMonth = DateTime.DaysInMonth(year, month);
		int sundays = 0;
		for (int day = 1; day <= daysInMonth; day++)
		{
			if (new DateOnly(year, month, day).DayOfWeek == DayOfWeek.Sunday)
			{
				sundays++;
			}
		}
		return daysInMonth - sundays;
	}

	/// <summary>Ngày hiện tại theo giờ Việt Nam (UTC+7).</summary>
	public static DateOnly GetVietnamToday()
	{
		return DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
	}

	public static bool IsManager(Employee? emp)
	{
		return emp?.User != null && string.Equals(emp.User.Role, "Manager", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// Danh sách ngày lễ được tính nghỉ hưởng lương (như ngày thường) cho Quản lý tại cửa hàng chỉ định:
	/// - Chỉ áp dụng cho role Manager.
	/// - Chỉ tính ở cửa hàng chính (hoặc nếu chưa gắn PrimaryStoreId) để tránh tính trùng nhiều cửa hàng.
	/// - Ngày lễ phải &gt;= StartDate, &lt;= today, và Quản lý không đi làm ngày đó ở bất kỳ cửa hàng nào.
	/// </summary>
	public static List<(DateOnly Date, string Name, decimal Multiplier)> GetManagerPaidHolidayOffDates(
		Employee emp,
		int storeId,
		Dictionary<DateOnly, (decimal Multiplier, string Name)> holidayMap,
		IReadOnlySet<DateOnly> workedHolidayDatesAnyStore,
		DateOnly today)
	{
		if (!IsManager(emp) || holidayMap.Count == 0)
		{
			return new List<(DateOnly Date, string Name, decimal Multiplier)>();
		}
		if (emp.PrimaryStoreId.HasValue && emp.PrimaryStoreId.Value != storeId)
		{
			return new List<(DateOnly Date, string Name, decimal Multiplier)>();
		}

		return holidayMap
			.Where(kv => kv.Key >= emp.StartDate
				&& kv.Key <= today
				&& !workedHolidayDatesAnyStore.Contains(kv.Key))
			.OrderBy(kv => kv.Key)
			.Select(kv => (kv.Key, kv.Value.Name, kv.Value.Multiplier))
			.ToList();
	}
}
