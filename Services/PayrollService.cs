using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Payroll;

namespace WorkforceManagement.Api.Services;

public class PayrollService
{
	private readonly AppDbContext _db;
	private readonly IConfiguration _config;

	public PayrollService(AppDbContext db, IConfiguration config)
	{
		_db = db;
		_config = config;
	}

	private int EmployeeConfirmDays =>
		Math.Clamp(_config.GetValue("Payroll:EmployeeConfirmDays", 7), 1, 90);

	public async Task<PayrollDto> GenerateAsync(GeneratePayrollDto req, int createdBy)
	{
		Store store = (await _db.Stores.AsNoTracking().FirstOrDefaultAsync((Store s) => s.Id == req.StoreId))
			?? throw new InvalidOperationException($"Không tìm thấy cửa hàng Id={req.StoreId} trong DB.");
		if (store.StandardWorkHoursPerDay <= 0m)
		{
			throw new InvalidOperationException("Cửa hàng chưa cấu hình giờ công chuẩn/ngày trong DB.");
		}
		DateOnly dateFrom = new DateOnly(req.Year, req.Month, 1);
		DateOnly dateTo = dateFrom.AddMonths(1).AddDays(-1);
		List<Attendance> attendances = await _db.Attendances.Where((Attendance a) =>
			a.StoreId == req.StoreId
			&& a.WorkDate >= dateFrom
			&& a.WorkDate <= dateTo
			&& a.Status == "Worked"
			&& a.ReviewStatus == "Confirmed"
			&& a.CheckOut != null).ToListAsync();
		List<int> employeeIds = attendances.Select((Attendance a) => a.EmployeeId).Distinct().ToList();
		if (employeeIds.Count == 0)
		{
			throw new InvalidOperationException($"Không có chấm công «Đi làm» đã ra ca tại cửa hàng này trong tháng {req.Month}/{req.Year}.");
		}
		List<Employee> employees = await _db.Employees
			.Include(e => e.User)
			.Where((Employee e) => employeeIds.Contains(e.Id) && e.IsActive)
			.ToListAsync();
		List<SalaryCoefficient> coefficients = await (from sc in _db.SalaryCoefficients
			where employeeIds.Contains(sc.EmployeeId) && sc.EffectiveFrom <= dateFrom
			orderby sc.EffectiveFrom descending, sc.CreatedAt descending
			select sc).ToListAsync();
        var missingSalary = employees.Where(e => !coefficients.Any(c => c.EmployeeId == e.Id)).Select(e => e.EmployeeCode).ToList();
        if (missingSalary.Count > 0)
            throw new InvalidOperationException("Nhân viên chưa có mức lương được duyệt cho kỳ này: " + string.Join(", ", missingSalary));
		Dictionary<int, EmployeeInsurance> insurances = await (from i in _db.EmployeeInsurances.Include((EmployeeInsurance i) => i.InsuranceRate)
			where employeeIds.Contains(i.EmployeeId)
			select i).ToDictionaryAsync((EmployeeInsurance i) => i.EmployeeId);
		Dictionary<DateOnly, (decimal Multiplier, string Name)> holidayMap = (await _db.Holidays
			.Where((Holiday h) => h.IsActive && h.Date >= dateFrom && h.Date <= dateTo)
			.ToListAsync())
			.GroupBy(h => h.Date)
			.ToDictionary(g => g.Key, g =>
			{
				Holiday h = g.First();
				return (h.Multiplier, string.IsNullOrWhiteSpace(h.Name) ? "Ngày lễ" : h.Name);
			});

		decimal standardCong = PayrollRules.GetStandardWorkDaysInMonth(req.Year, req.Month);
		DateOnly today = PayrollRules.GetVietnamToday();
		HashSet<int> managerIds = employees.Where(PayrollRules.IsManager).Select(e => e.Id).ToHashSet();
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

		// Mỗi lần tính = 1 bản ghi mới (không ghi đè bản cũ).
		Payroll payroll = new Payroll
		{
			StoreId = req.StoreId,
			Month = req.Month,
			Year = req.Year,
			CreatedBy = createdBy,
			CreatedAt = DateTime.UtcNow,
			Status = "Draft",
		};
		_db.Payrolls.Add(payroll);
		await _db.SaveChangesAsync();

		List<PayrollDetail> list = new List<PayrollDetail>();
		foreach (Employee emp in employees)
		{
			List<Attendance> list2 = attendances.Where((Attendance a) => a.EmployeeId == emp.Id).ToList();
			if (list2.Count == 0)
			{
				continue;
			}
			int distinctDays = list2.Select((Attendance a) => a.WorkDate).Distinct().Count();
			decimal attendanceDays = distinctDays;
			// Cộng giờ đúng phút — không làm tròn trước khi nhân đơn giá.
			decimal workedHours = list2.Sum((Attendance a) => a.WorkedHours);
			const decimal overtimeHours = 0m;
			SalaryCoefficient salaryCoefficient = coefficients.FirstOrDefault((SalaryCoefficient sc) => sc.EmployeeId == emp.Id);
			decimal num2 = salaryCoefficient?.BaseSalaryPerHour ?? 0m;
			string text = salaryCoefficient?.SalaryType ?? "Hourly";
			decimal coef = (salaryCoefficient != null && salaryCoefficient.Coefficient > 0m) ? salaryCoefficient.Coefficient : 1m;
			decimal hoursPerCong = store.StandardWorkHoursPerDay > 0m ? store.StandardWorkHoursPerDay : 8m;

			decimal cong = list2
				.GroupBy((Attendance a) => a.WorkDate)
				.Sum((IGrouping<DateOnly, Attendance> g) =>
				{
					decimal dayHours = g.Sum((Attendance a) => a.WorkedHours);
					if (dayHours <= 0m) return 0m;
					return Math.Min(1m, dayHours / hoursPerCong);
				});
			HashSet<DateOnly> workedHolidaysForEmp = managerWorkedHolidaysAnyStore.TryGetValue(emp.Id, out var holSet)
				? holSet
				: new HashSet<DateOnly>();
			var paidHolidayOffs = PayrollRules.GetManagerPaidHolidayOffDates(emp, req.StoreId, holidayMap, workedHolidaysForEmp, today);
			decimal workedDays = Math.Round(cong + paidHolidayOffs.Count, 2, MidpointRounding.AwayFromZero);

			decimal grossSalary;
			List<string> noteParts = new List<string>();
			if (text == "Monthly")
			{
				decimal congForPay = Math.Min(workedDays, standardCong);
				decimal monthlyPay = num2 * coef;
				decimal missingCong = Math.Max(0m, standardCong - congForPay);
				// Đơn giá 1 công thiếu = lương tháng / chuẩn công tháng (tổng ngày trong tháng trừ Chủ nhật).
				grossSalary = Math.Round(monthlyPay - (monthlyPay / standardCong) * missingCong, 0, MidpointRounding.AwayFromZero);
				if (grossSalary < 0m) grossSalary = 0m;
				if (grossSalary > monthlyPay) grossSalary = monthlyPay;

				decimal dailyRate = monthlyPay / standardCong;
				foreach (DateOnly holidayDate in list2.Select((Attendance a) => a.WorkDate).Distinct())
				{
					if (holidayMap.TryGetValue(holidayDate, out var hol))
					{
						decimal extra = Math.Round(dailyRate * (hol.Multiplier - 1m), 0, MidpointRounding.AwayFromZero);
						if (extra > 0m)
						{
							grossSalary += extra;
							noteParts.Add($"Cộng lương ngày lễ «{hol.Name}» {holidayDate:dd/MM}: +{extra:N0}đ (x{hol.Multiplier}, đã cộng vào lương gộp)");
						}
					}
				}
				foreach (var hol in paidHolidayOffs)
				{
					noteParts.Add($"Nghỉ lễ hưởng lương «{hol.Name}» {hol.Date:dd/MM}: +1 công (tính lương như ngày thường)");
				}
			}
			else
			{
				grossSalary = default(decimal);
				foreach (Attendance item2 in list2)
				{
					decimal h = item2.WorkedHours;
					if (holidayMap.TryGetValue(item2.WorkDate, out var hol))
					{
						decimal dayPay = Math.Round(h * num2 * coef * hol.Multiplier, 0, MidpointRounding.AwayFromZero);
						decimal basePay = Math.Round(h * num2 * coef, 0, MidpointRounding.AwayFromZero);
						decimal extra = dayPay - basePay;
						grossSalary += dayPay;
						if (extra > 0m)
						{
							noteParts.Add($"Cộng lương ngày lễ «{hol.Name}» {item2.WorkDate:dd/MM}: +{extra:N0}đ (x{hol.Multiplier}, đã cộng vào lương gộp)");
						}
						continue;
					}
					grossSalary += h * num2 * coef;
				}
				foreach (var hol in paidHolidayOffs)
				{
					decimal offDayPay = Math.Round(hoursPerCong * num2 * coef, 0, MidpointRounding.AwayFromZero);
					grossSalary += offDayPay;
					noteParts.Add($"Nghỉ lễ hưởng lương «{hol.Name}» {hol.Date:dd/MM}: +{offDayPay:N0}đ (1 ngày chuẩn {hoursPerCong:0.##}h, tính lương như ngày thường)");
				}
				// Chỉ làm tròn tiền VND cuối kỳ; giờ/phút giữ nguyên khi nhân.
				grossSalary = Math.Round(grossSalary, 0, MidpointRounding.AwayFromZero);
			}
			decimal num5 = default(decimal);
			int num6 = (dateFrom.Year - emp.StartDate.Year) * 12 + (dateFrom.Month - emp.StartDate.Month);
			if (num6 > 2 && emp.DateOfBirth.HasValue && emp.DateOfBirth.Value.Month == req.Month)
			{
				num5 = 300000m;
				noteParts.Add($"Thưởng sinh nhật T.{req.Month}/{req.Year}: +{num5:N0}đ (sinh nhật {emp.DateOfBirth.Value:dd/MM}, cột Thưởng — không phải Phụ cấp)");
			}
			decimal num7 = default(decimal);
			if (insurances.TryGetValue(emp.Id, out var value3) && value3.Mode == "CompanyProvided")
			{
				InsuranceRate insuranceRate = value3.InsuranceRate;
				if (insuranceRate != null && insuranceRate.IsActive)
				{
					num7 = insuranceRate.Amount;
				}
				else if (value3.MonthlyPremium > 0m)
				{
					num7 = value3.MonthlyPremium;
				}
			}
			if (num7 > 0m)
			{
				noteParts.Add($"Trừ BH công ty: -{num7:N0}đ");
			}
			list.Add(new PayrollDetail
			{
				PayrollId = payroll.Id,
				EmployeeId = emp.Id,
				WorkedDays = workedDays,
				AttendanceDays = attendanceDays,
				WorkedHours = workedHours,
				OvertimeHours = overtimeHours,
				BaseSalaryPerHour = num2,
				SalaryType = text,
				Coefficient = coef,
				GrossSalary = grossSalary,
				Bonus = num5,
				DeliveryAllowance = 0m,
				InsuranceDeduction = num7,
				Deduction = num7,
				Note = noteParts.Count > 0 ? string.Join("; ", noteParts) : null
			});
		}
		_db.PayrollDetails.AddRange(list);
		payroll.TotalAmount = list.Sum((PayrollDetail d) => d.GrossSalary + d.Bonus + d.DeliveryAllowance - d.Deduction);
		await AddAuditAsync(payroll.Id, createdBy, "Created", null, "Draft",
			$"Tạo bảng lương T.{req.Month}/{req.Year} — {list.Count} NV, tổng {payroll.TotalAmount:N0} đ.");
		await _db.SaveChangesAsync();
		return await GetByIdAsync(payroll.Id);
	}

	public async Task<PayrollDto> GetByIdAsync(int id)
	{
		Payroll p = (await QueryPayrolls(includeDetails: true)
			.FirstOrDefaultAsync((Payroll x) => x.Id == id)) ?? throw new KeyNotFoundException("Không tìm thấy bảng lương.");
		int logCount = await SafeCountLogsAsync(id);
		return MapDto(p, logCount);
	}

	public async Task<List<PayrollDto>> GetAllAsync(int? storeId, int? month, int? year, string? status)
	{
		IQueryable<Payroll> source = QueryPayrolls(includeDetails: false);
		if (storeId.HasValue)
			source = source.Where((Payroll x) => x.StoreId == storeId.Value);
		if (month.HasValue)
			source = source.Where((Payroll x) => x.Month == month.Value);
		if (year.HasValue)
			source = source.Where((Payroll x) => x.Year == year.Value);
		if (!string.IsNullOrEmpty(status))
			source = source.Where((Payroll x) => x.Status == status);

		List<Payroll> rows = await source
			.OrderByDescending((Payroll x) => x.Year)
			.ThenByDescending((Payroll x) => x.Month)
			.ThenByDescending((Payroll x) => x.CreatedAt)
			.ThenByDescending((Payroll x) => x.Id)
			.ToListAsync();

		List<int> ids = rows.Select(r => r.Id).ToList();
		Dictionary<int, int> logCounts = await SafeLogCountsAsync(ids);
		Dictionary<int, (decimal Hours, decimal Days, int Count, int Confirmed, int Pending)> aggregates = await SafeDetailAggregatesAsync(ids);
		return rows.Select(p =>
		{
			PayrollDto dto = MapDto(p, logCounts.GetValueOrDefault(p.Id));
			if (aggregates.TryGetValue(p.Id, out var agg))
			{
				dto.TotalWorkedHours = agg.Hours;
				dto.TotalWorkedDays = agg.Days;
				dto.EmployeeCount = agg.Count;
				dto.ConfirmedEmployeeCount = agg.Confirmed;
				dto.PendingConfirmCount = agg.Pending;
			}
			return dto;
		}).ToList();
	}

	private async Task<Dictionary<int, (decimal Hours, decimal Days, int Count, int Confirmed, int Pending)>> SafeDetailAggregatesAsync(List<int> payrollIds)
	{
		if (payrollIds.Count == 0)
			return new Dictionary<int, (decimal, decimal, int, int, int)>();
		try
		{
			return (await _db.PayrollDetails.AsNoTracking()
				.Where(d => payrollIds.Contains(d.PayrollId))
				.GroupBy(d => d.PayrollId)
				.Select(g => new
				{
					PayrollId = g.Key,
					Hours = g.Sum(d => d.WorkedHours),
					Days = g.Sum(d => d.WorkedDays),
					Count = g.Count(),
					Confirmed = g.Count(d => d.EmployeeConfirmStatus == "Confirmed" || d.EmployeeConfirmStatus == "AutoConfirmed"),
					Pending = g.Count(d => d.EmployeeConfirmStatus == "Pending"),
				})
				.ToListAsync())
				.ToDictionary(x => x.PayrollId, x => (x.Hours, x.Days, x.Count, x.Confirmed, x.Pending));
		}
		catch
		{
			return new Dictionary<int, (decimal, decimal, int, int, int)>();
		}
	}

	public async Task<List<PayrollAuditLogDto>> GetLogsAsync(int payrollId)
	{
		try
		{
			List<PayrollAuditLog> logs = await _db.PayrollAuditLogs
				.AsNoTracking()
				.Include(l => l.ChangedByUser)
				.Where(l => l.PayrollId == payrollId)
				.OrderByDescending(l => l.CreatedAt)
				.ThenByDescending(l => l.Id)
				.ToListAsync();
			return logs.Select(MapLogDto).ToList();
		}
		catch
		{
			return new List<PayrollAuditLogDto>();
		}
	}

	public async Task DeleteAsync(int id, bool isAdmin)
	{
		Payroll payroll = (await _db.Payrolls
			.Include((Payroll x) => x.Details)
			.Include((Payroll x) => x.Payments)
			.FirstOrDefaultAsync((Payroll x) => x.Id == id))
			?? throw new KeyNotFoundException("Không tìm thấy bảng lương.");

		if (!isAdmin && payroll.Status != "Draft")
		{
			throw new InvalidOperationException("Quản lý chỉ được xóa bảng lương ở trạng thái Nháp. Liên hệ Admin để xóa bảng đã duyệt/đã trả.");
		}

		try
		{
			List<PayrollAuditLog> logs = await _db.PayrollAuditLogs.Where(l => l.PayrollId == id).ToListAsync();
			if (logs.Count > 0)
				_db.PayrollAuditLogs.RemoveRange(logs);
		}
		catch
		{
			// Bảng audit chưa có — bỏ qua.
		}
		if (payroll.Payments.Count > 0)
			_db.Payments.RemoveRange(payroll.Payments);
		if (payroll.Details.Count > 0)
			_db.PayrollDetails.RemoveRange(payroll.Details);
		_db.Payrolls.Remove(payroll);
		await _db.SaveChangesAsync();
	}

	public async Task<PayrollDto> ApproveAsync(int id, int approvedBy)
	{
		Payroll payroll = (await _db.Payrolls.Include((Payroll x) => x.Details).FirstOrDefaultAsync((Payroll x) => x.Id == id))
			?? throw new KeyNotFoundException();
		if (payroll.Status != "Draft")
		{
			throw new InvalidOperationException("Chỉ có thể duyệt bảng lương ở trạng thái Draft.");
		}
		string from = payroll.Status;
		DateTime now = DateTime.UtcNow;
		int days = EmployeeConfirmDays;
		payroll.Status = "Approved";
		payroll.ApprovedBy = approvedBy;
		payroll.ApprovedAt = now;
		payroll.EmployeeConfirmDeadline = now.AddDays(days);
		foreach (PayrollDetail detail in payroll.Details)
		{
			detail.EmployeeConfirmStatus = "Pending";
			detail.EmployeeConfirmedAt = null;
		}
		await AddAuditAsync(
			id,
			approvedBy,
			"StatusChanged",
			from,
			"Approved",
			$"Duyệt bảng lương. NV xác nhận trong {days} ngày (hạn {payroll.EmployeeConfirmDeadline:yyyy-MM-dd HH:mm} UTC); hết hạn tự xác nhận đúng.");
		await _db.SaveChangesAsync();
		return await GetByIdAsync(id);
	}

	/// <summary>NV xác nhận phiếu lương của mình sau khi QL duyệt.</summary>
	public async Task<PayrollDto> ConfirmMineAsync(int payrollId, int employeeId)
	{
		Payroll payroll = (await _db.Payrolls.Include((Payroll x) => x.Details)
			.FirstOrDefaultAsync((Payroll x) => x.Id == payrollId))
			?? throw new KeyNotFoundException();
		if (payroll.Status is not ("Approved" or "Paid"))
		{
			throw new InvalidOperationException("Chỉ xác nhận phiếu khi bảng lương đã được duyệt.");
		}
		PayrollDetail detail = payroll.Details.FirstOrDefault((PayrollDetail d) => d.EmployeeId == employeeId)
			?? throw new InvalidOperationException("Không có dòng lương của bạn trong bảng này.");
		if (detail.EmployeeConfirmStatus is "Confirmed" or "AutoConfirmed")
		{
			return await GetByIdAsync(payrollId);
		}
		// Pending = sau duyệt mới; None = bảng duyệt trước khi bật tính năng xác nhận
		if (detail.EmployeeConfirmStatus is not ("Pending" or "None"))
		{
			throw new InvalidOperationException("Phiếu lương chưa mở xác nhận cho bạn.");
		}
		detail.EmployeeConfirmStatus = "Confirmed";
		detail.EmployeeConfirmedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return await GetByIdAsync(payrollId);
	}

	/// <summary>Hết hạn xác nhận → đánh dấu đúng (AutoConfirmed).</summary>
	public async Task<int> AutoConfirmExpiredAsync()
	{
		DateTime now = DateTime.UtcNow;
		List<PayrollDetail> expired = await (
			from d in _db.PayrollDetails.Include((PayrollDetail x) => x.Payroll)
			where d.EmployeeConfirmStatus == "Pending"
				&& d.Payroll.EmployeeConfirmDeadline != null
				&& d.Payroll.EmployeeConfirmDeadline < now
				&& (d.Payroll.Status == "Approved" || d.Payroll.Status == "Paid")
			select d).ToListAsync();
		if (expired.Count == 0) return 0;
		foreach (PayrollDetail d in expired)
		{
			d.EmployeeConfirmStatus = "AutoConfirmed";
			d.EmployeeConfirmedAt = now;
		}
		await _db.SaveChangesAsync();
		return expired.Count;
	}

	public async Task<PayrollDto> MarkPaidAsync(int id, int recordedBy)
	{
		Payroll payroll = (await _db.Payrolls.Include((Payroll x) => x.Details).ThenInclude((PayrollDetail d) => d.Employee).FirstOrDefaultAsync((Payroll x) => x.Id == id)) ?? throw new KeyNotFoundException();
		if (payroll.Status != "Approved")
		{
			throw new InvalidOperationException("Chỉ có thể đánh dấu đã trả khi bảng lương đã Approved.");
		}
		string from = payroll.Status;
		payroll.Status = "Paid";
		foreach (PayrollDetail detail in payroll.Details)
		{
			_db.Payments.Add(new Payment
			{
				PayrollId = payroll.Id,
				EmployeeId = detail.EmployeeId,
				Amount = detail.NetSalary,
				PaymentDate = DateOnly.FromDateTime(DateTime.UtcNow),
				PaymentMethod = "Transfer",
				RecordedBy = recordedBy
			});
		}
		await AddAuditAsync(id, recordedBy, "StatusChanged", from, "Paid", $"Đánh dấu đã trả — {payroll.Details.Count} NV.");
		await _db.SaveChangesAsync();
		return await GetByIdAsync(id);
	}

	public async Task<PayrollDto> RevertToDraftAsync(int id, int changedBy)
	{
		Payroll payroll = (await _db.Payrolls.Include((Payroll x) => x.Payments).FirstOrDefaultAsync((Payroll x) => x.Id == id))
			?? throw new KeyNotFoundException();
		if (payroll.Status == "Draft")
		{
			throw new InvalidOperationException("Bảng lương đang ở trạng thái Nháp.");
		}
		if (payroll.Status is not ("Approved" or "Paid"))
		{
			throw new InvalidOperationException($"Không thể thu hồi từ trạng thái {payroll.Status}.");
		}
		string from = payroll.Status;
		if (payroll.Payments.Count > 0)
		{
			_db.Payments.RemoveRange(payroll.Payments);
		}
		payroll.Status = "Draft";
		payroll.ApprovedBy = null;
		payroll.ApprovedAt = null;
		payroll.EmployeeConfirmDeadline = null;
		foreach (PayrollDetail detail in await _db.PayrollDetails.Where(d => d.PayrollId == id).ToListAsync())
		{
			detail.EmployeeConfirmStatus = "None";
			detail.EmployeeConfirmedAt = null;
		}
		await AddAuditAsync(id, changedBy, "StatusChanged", from, "Draft", "Thu hồi về Nháp.");
		await _db.SaveChangesAsync();
		return await GetByIdAsync(id);
	}

	public async Task UpdateDetailAsync(int payrollId, int detailId, UpdatePayrollDetailDto dto, int changedBy, bool isAdmin = false)
	{
		Payroll p = (await _db.Payrolls.FindAsync(payrollId)) ?? throw new KeyNotFoundException();
		if (p.Status != "Draft" && !isAdmin)
		{
			throw new InvalidOperationException("Chỉ có thể sửa bảng lương ở trạng thái Draft (Admin được phép sửa mọi trạng thái).");
		}
		PayrollDetail payrollDetail = (await _db.PayrollDetails.Include(d => d.Employee).Include(d => d.Allowances).FirstOrDefaultAsync(d => d.Id == detailId))
			?? throw new KeyNotFoundException();
		if (payrollDetail.PayrollId != payrollId)
		{
			throw new InvalidOperationException("Detail không thuộc payroll này.");
		}

		List<string> changes = new List<string>();
        if (!isAdmin && dto.BaseSalaryPerHour.HasValue && dto.BaseSalaryPerHour.Value != payrollDetail.BaseSalaryPerHour)
            throw new SalaryChangeException(403, "Quản lý không được sửa đơn giá lương. Vui lòng gửi đề xuất bậc lương để Admin duyệt.");
		bool needsReconfirm = false;
		string empLabel = payrollDetail.Employee != null
			? $"{payrollDetail.Employee.FullName} ({payrollDetail.Employee.EmployeeCode})"
			: $"NV#{payrollDetail.EmployeeId}";

		if (dto.Bonus.HasValue && dto.Bonus.Value != payrollDetail.Bonus)
		{
			changes.Add($"thưởng {payrollDetail.Bonus:N0}→{dto.Bonus.Value:N0}");
			payrollDetail.Bonus = Math.Max(0m, dto.Bonus.Value);
			needsReconfirm = true;
		}
		if (dto.Allowances != null)
		{
			_db.PayrollDetailAllowances.RemoveRange(payrollDetail.Allowances);
			payrollDetail.Allowances.Clear();

			decimal newTotalAllowance = 0m;
			int totalDeliveryTrips = 0;
			foreach (var item in dto.Allowances)
			{
				var code = string.IsNullOrWhiteSpace(item.Code) ? "DELIVERY" : item.Code.Trim().ToUpperInvariant();
				var allowance = new PayrollDetailAllowance
				{
					PayrollDetailId = detailId,
					Code = code,
					Name = string.IsNullOrWhiteSpace(item.Name) ? (code == "DELIVERY" ? "Giao hàng" : "Phụ cấp") : item.Name.Trim(),
					Note = item.Note,
					CreatedAt = DateTime.UtcNow,
					UpdatedAt = DateTime.UtcNow
				};

				if (code == "DELIVERY")
				{
					allowance.CalculationType = "PerUnit";
					allowance.Quantity = Math.Max(0m, item.Quantity);
					totalDeliveryTrips += (int)allowance.Quantity;
					allowance.UnitPrice = isAdmin && item.UnitPrice.HasValue ? Math.Max(0m, item.UnitPrice.Value) : 8000m;
					allowance.Amount = allowance.Quantity * allowance.UnitPrice;
				}
				else
				{
					allowance.CalculationType = item.CalculationType ?? "Fixed";
					allowance.Quantity = Math.Max(0m, item.Quantity);
					if (allowance.CalculationType == "PerUnit")
					{
						allowance.UnitPrice = Math.Max(0m, item.UnitPrice ?? 0m);
						allowance.Amount = allowance.Quantity * allowance.UnitPrice;
					}
					else
					{
						allowance.UnitPrice = Math.Max(0m, item.Amount ?? 0m);
						allowance.Amount = allowance.UnitPrice;
					}
				}

				if (allowance.Amount > 0 || allowance.Quantity > 0 || !string.IsNullOrWhiteSpace(allowance.Note))
				{
					payrollDetail.Allowances.Add(allowance);
					newTotalAllowance += allowance.Amount;
				}
			}

			if (newTotalAllowance != payrollDetail.DeliveryAllowance)
			{
				changes.Add($"phụ cấp {payrollDetail.DeliveryAllowance:N0}→{newTotalAllowance:N0} (ship: {totalDeliveryTrips} lượt)");
				payrollDetail.DeliveryAllowance = newTotalAllowance;
				needsReconfirm = true;
			}
		}
		else if (isAdmin && dto.DeliveryAllowance.HasValue)
		{
			decimal next = Math.Max(0m, dto.DeliveryAllowance.Value);
			if (next != payrollDetail.DeliveryAllowance)
			{
				changes.Add($"phụ cấp {payrollDetail.DeliveryAllowance:N0}→{next:N0}");
				payrollDetail.DeliveryAllowance = next;
				needsReconfirm = true;
			}
		}
		if (dto.Deduction.HasValue)
		{
			decimal next = Math.Max(payrollDetail.InsuranceDeduction, dto.Deduction.Value);
			if (next != payrollDetail.Deduction)
			{
				changes.Add($"khấu trừ {payrollDetail.Deduction:N0}→{next:N0}");
				payrollDetail.Deduction = next;
				needsReconfirm = true;
			}
		}
		if (dto.Note != null && dto.Note != payrollDetail.Note)
		{
			changes.Add("ghi chú");
			payrollDetail.Note = dto.Note;
		}
		if (isAdmin)
		{
			if (dto.GrossSalary.HasValue)
			{
				decimal next = Math.Max(0m, dto.GrossSalary.Value);
				if (next != payrollDetail.GrossSalary)
				{
					changes.Add($"lương gộp {payrollDetail.GrossSalary:N0}→{next:N0}");
					payrollDetail.GrossSalary = next;
					needsReconfirm = true;
				}
			}
			if (dto.WorkedDays.HasValue)
			{
				decimal next = Math.Max(0m, dto.WorkedDays.Value);
				if (next != payrollDetail.WorkedDays)
				{
					changes.Add($"công {payrollDetail.WorkedDays:0.##}→{next:0.##}");
					payrollDetail.WorkedDays = next;
					needsReconfirm = true;
				}
			}
			if (dto.AttendanceDays.HasValue)
			{
				decimal next = Math.Max(0m, dto.AttendanceDays.Value);
				if (next != payrollDetail.AttendanceDays)
				{
					changes.Add($"ngày đi làm {payrollDetail.AttendanceDays:0.##}→{next:0.##}");
					payrollDetail.AttendanceDays = next;
					needsReconfirm = true;
				}
			}
			if (dto.WorkedHours.HasValue)
			{
				decimal next = Math.Max(0m, dto.WorkedHours.Value);
				if (next != payrollDetail.WorkedHours)
				{
					changes.Add($"giờ {payrollDetail.WorkedHours:0.####}→{next:0.####}");
					payrollDetail.WorkedHours = next;
					needsReconfirm = true;
				}
			}
			if (dto.OvertimeHours.HasValue)
			{
				decimal next = Math.Max(0m, dto.OvertimeHours.Value);
				if (next != payrollDetail.OvertimeHours)
				{
					changes.Add($"OT {payrollDetail.OvertimeHours:0.##}→{next:0.##}");
					payrollDetail.OvertimeHours = next;
					needsReconfirm = true;
				}
			}
			if (dto.BaseSalaryPerHour.HasValue)
			{
				decimal next = Math.Max(0m, dto.BaseSalaryPerHour.Value);
				if (next != payrollDetail.BaseSalaryPerHour)
				{
					changes.Add($"mức lương {payrollDetail.BaseSalaryPerHour:N0}→{next:N0}");
					payrollDetail.BaseSalaryPerHour = next;
					needsReconfirm = true;
				}
			}
			if (payrollDetail.Employee != null)
			{
				if (dto.BankName != null)
				{
					string? next = BankText.ToUpperNoAccent(dto.BankName);
					if (next != BankText.ToUpperNoAccent(payrollDetail.Employee.BankName))
					{
						changes.Add($"ngân hàng → {next ?? "—"}");
						payrollDetail.Employee.BankName = next;
						needsReconfirm = true;
					}
				}
				if (dto.BankAccountName != null)
				{
					string? next = BankText.ToUpperNoAccent(dto.BankAccountName)
						?? BankText.ToUpperNoAccent(payrollDetail.Employee.FullName);
					if (next != BankText.ToUpperNoAccent(payrollDetail.Employee.BankAccountName))
					{
						changes.Add($"tên TK → {next ?? "—"}");
						payrollDetail.Employee.BankAccountName = next;
						needsReconfirm = true;
					}
				}
				if (dto.BankAccountNo != null)
				{
					string? next = string.IsNullOrWhiteSpace(dto.BankAccountNo) ? null : dto.BankAccountNo.Trim();
					if (next != payrollDetail.Employee.BankAccountNo)
					{
						changes.Add("số TK");
						payrollDetail.Employee.BankAccountNo = next;
						needsReconfirm = true;
					}
				}
			}
		}

		if (needsReconfirm && p.Status is "Approved" or "Paid")
		{
			string prevConfirm = string.IsNullOrWhiteSpace(payrollDetail.EmployeeConfirmStatus)
				? "None"
				: payrollDetail.EmployeeConfirmStatus;
			if (prevConfirm != "Pending")
			{
				payrollDetail.EmployeeConfirmStatus = "Pending";
				payrollDetail.EmployeeConfirmedAt = null;
				changes.Add($"NV xác nhận lại ({prevConfirm}→Pending)");
			}
			DateTime now = DateTime.UtcNow;
			if (!p.EmployeeConfirmDeadline.HasValue || p.EmployeeConfirmDeadline.Value < now)
			{
				p.EmployeeConfirmDeadline = now.AddDays(EmployeeConfirmDays);
			}
		}

		List<PayrollDetail> allDetails = await _db.PayrollDetails.Where((PayrollDetail d) => d.PayrollId == payrollId).ToListAsync();
		p.TotalAmount = allDetails.Sum((PayrollDetail d) => d.GrossSalary + d.Bonus + d.DeliveryAllowance - d.Deduction);

		if (changes.Count > 0)
		{
			await AddAuditAsync(payrollId, changedBy, "DetailUpdated", p.Status, p.Status,
				$"Sửa {empLabel}: {string.Join("; ", changes)}");
		}
		await _db.SaveChangesAsync();
	}

	private IQueryable<Payroll> QueryPayrolls(bool includeDetails = true)
	{
		IQueryable<Payroll> q = _db.Payrolls
			.AsNoTracking()
			.Include((Payroll x) => x.Store)
			.Include((Payroll x) => x.CreatedByUser)
			.Include((Payroll x) => x.ApprovedByUser);
		if (includeDetails)
		{
			q = q.Include((Payroll x) => x.Details).ThenInclude((PayrollDetail d) => d.Employee)
			     .Include((Payroll x) => x.Details).ThenInclude((PayrollDetail d) => d.Allowances);
		}
		return q;
	}

	private async Task<int> SafeCountLogsAsync(int payrollId)
	{
		try
		{
			return await _db.PayrollAuditLogs.AsNoTracking().CountAsync(l => l.PayrollId == payrollId);
		}
		catch
		{
			return 0;
		}
	}

	private async Task<Dictionary<int, int>> SafeLogCountsAsync(List<int> ids)
	{
		if (ids.Count == 0) return new Dictionary<int, int>();
		try
		{
			return (await _db.PayrollAuditLogs.AsNoTracking()
				.Where(l => ids.Contains(l.PayrollId))
				.GroupBy(l => l.PayrollId)
				.Select(g => new { PayrollId = g.Key, Cnt = g.Count() })
				.ToListAsync())
				.ToDictionary(x => x.PayrollId, x => x.Cnt);
		}
		catch
		{
			return new Dictionary<int, int>();
		}
	}

	private async Task AddAuditAsync(int payrollId, int changedBy, string action, string? fromStatus, string? toStatus, string? message)
	{
		try
		{
			_db.PayrollAuditLogs.Add(new PayrollAuditLog
			{
				PayrollId = payrollId,
				Action = action,
				FromStatus = fromStatus,
				ToStatus = toStatus,
				Message = message,
				ChangedBy = changedBy,
				CreatedAt = DateTime.UtcNow,
			});
		}
		catch
		{
			// Bảng audit chưa có — bỏ qua, không chặn nghiệp vụ.
		}
		await Task.CompletedTask;
	}

	/// <summary>Chi tiết từng ngày làm trong kỳ lương (vào/ra, giờ, công, tiền ước tính).</summary>
	public async Task<PayrollDailyBreakdownDto> GetDailyBreakdownAsync(int payrollId, int detailId)
	{
		Payroll payroll = (await _db.Payrolls.Include(p => p.Store).AsNoTracking()
			.FirstOrDefaultAsync(p => p.Id == payrollId)) ?? throw new KeyNotFoundException("Không tìm thấy bảng lương.");
		PayrollDetail detail = (await _db.PayrollDetails.Include(d => d.Employee).ThenInclude(e => e!.User).AsNoTracking()
			.FirstOrDefaultAsync(d => d.Id == detailId && d.PayrollId == payrollId))
			?? throw new KeyNotFoundException("Không tìm thấy dòng lương.");

		DateOnly dateFrom = new DateOnly(payroll.Year, payroll.Month, 1);
		DateOnly dateTo = dateFrom.AddMonths(1).AddDays(-1);
		decimal hoursPerCong = payroll.Store?.StandardWorkHoursPerDay > 0m
			? payroll.Store.StandardWorkHoursPerDay
			: 8m;
		string salaryType = string.IsNullOrWhiteSpace(detail.SalaryType) ? "Hourly" : detail.SalaryType;
		decimal rate = detail.BaseSalaryPerHour;
		decimal coef = detail.Coefficient > 0m ? detail.Coefficient : 1m;

		Dictionary<DateOnly, (decimal Multiplier, string Name)> holidayMap = (await _db.Holidays
			.Where((Holiday h) => h.IsActive && h.Date >= dateFrom && h.Date <= dateTo)
			.ToListAsync())
			.GroupBy(h => h.Date)
			.ToDictionary(g => g.Key, g =>
			{
				Holiday h = g.First();
				return (h.Multiplier, string.IsNullOrWhiteSpace(h.Name) ? "Ngày lễ" : h.Name);
			});

		List<Attendance> rows = await _db.Attendances.AsNoTracking()
			.Where(a =>
				a.EmployeeId == detail.EmployeeId
				&& a.StoreId == payroll.StoreId
				&& a.WorkDate >= dateFrom
				&& a.WorkDate <= dateTo
				&& a.Status == "Worked"
				&& a.ReviewStatus == "Confirmed"
				&& a.CheckOut != null)
			.OrderBy(a => a.WorkDate)
			.ThenBy(a => a.CheckIn)
			.ToListAsync();

		List<PayrollDailyRowDto> days = new();
		decimal totalHours = 0m;
		decimal totalCong = 0m;
		decimal totalPay = 0m;
		int standardCong = PayrollRules.GetStandardWorkDaysInMonth(payroll.Year, payroll.Month);
		decimal monthlyPay = rate * coef;
		decimal dailyMonthlyRate = monthlyPay / standardCong;

		foreach (Attendance a in rows)
		{
			decimal h = a.WorkedHours;
			decimal cong = h <= 0m ? 0m : Math.Min(1m, Math.Round(h / hoursPerCong, 4, MidpointRounding.AwayFromZero));
			holidayMap.TryGetValue(a.WorkDate, out var hol);
			decimal mult = hol.Multiplier > 0m ? hol.Multiplier : 1m;
			decimal pay;
			if (string.Equals(salaryType, "Monthly", StringComparison.OrdinalIgnoreCase))
			{
				pay = Math.Round(dailyMonthlyRate * cong, 0, MidpointRounding.AwayFromZero);
				if (mult > 1m)
				{
					pay += Math.Round(dailyMonthlyRate * (mult - 1m), 0, MidpointRounding.AwayFromZero);
				}
			}
			else
			{
				pay = Math.Round(h * rate * coef * mult, 0, MidpointRounding.AwayFromZero);
			}

			totalHours += h;
			totalCong += cong;
			totalPay += pay;

			days.Add(new PayrollDailyRowDto
			{
				WorkDate = a.WorkDate.ToString("yyyy-MM-dd"),
				CheckIn = a.CheckIn.ToString("HH:mm"),
				CheckOut = a.CheckOut?.ToString("HH:mm") ?? "—",
				Hours = h,
				Cong = Math.Round(cong, 2, MidpointRounding.AwayFromZero),
				Pay = pay,
				HolidayName = mult > 1m ? hol.Name : null,
				HolidayMultiplier = mult > 1m ? mult : null,
				Note = a.Note,
			});
		}

		if (PayrollRules.IsManager(detail.Employee) && holidayMap.Count > 0)
		{
			List<DateOnly> holDates = holidayMap.Keys.ToList();
			HashSet<DateOnly> workedHolDatesAnyStore = (await _db.Attendances.AsNoTracking()
				.Where(a => a.EmployeeId == detail.EmployeeId
					&& holDates.Contains(a.WorkDate)
					&& a.Status == "Worked"
					&& a.ReviewStatus == "Confirmed"
					&& a.CheckOut != null)
				.Select(a => a.WorkDate)
				.Distinct()
				.ToListAsync()).ToHashSet();

			var paidHolidayOffs = PayrollRules.GetManagerPaidHolidayOffDates(
				detail.Employee!,
				payroll.StoreId,
				holidayMap,
				workedHolDatesAnyStore,
				PayrollRules.GetVietnamToday());

			foreach (var hol in paidHolidayOffs)
			{
				decimal pay = string.Equals(salaryType, "Monthly", StringComparison.OrdinalIgnoreCase)
					? Math.Round(dailyMonthlyRate, 0, MidpointRounding.AwayFromZero)
					: Math.Round(hoursPerCong * rate * coef, 0, MidpointRounding.AwayFromZero);
				totalCong += 1m;
				totalPay += pay;
				days.Add(new PayrollDailyRowDto
				{
					WorkDate = hol.Date.ToString("yyyy-MM-dd"),
					CheckIn = "Nghỉ lễ",
					CheckOut = "—",
					Hours = 0m,
					Cong = 1m,
					Pay = pay,
					HolidayName = hol.Name,
					HolidayMultiplier = 1m,
					Note = "Nghỉ lễ hưởng lương (Quản lý)",
				});
			}

			if (paidHolidayOffs.Count > 0)
			{
				days = days.OrderBy(x => x.WorkDate).ThenBy(x => x.CheckIn).ToList();
			}
		}

		return new PayrollDailyBreakdownDto
		{
			EmployeeId = detail.EmployeeId,
			EmployeeName = detail.Employee?.FullName ?? "",
			EmployeeCode = detail.Employee?.EmployeeCode ?? "",
			Month = payroll.Month,
			Year = payroll.Year,
			SalaryType = salaryType,
			BaseSalaryPerHour = rate,
			Coefficient = coef,
			HoursPerCong = hoursPerCong,
			StandardWorkDays = standardCong,
			Days = days,
			TotalHours = totalHours,
			TotalCong = Math.Round(totalCong, 2, MidpointRounding.AwayFromZero),
			TotalPay = totalPay,
		};
	}

	private static string UserDisplay(User? u)
	{
		if (u == null) return "";
		return u.Username ?? $"User#{u.Id}";
	}

	private static PayrollAuditLogDto MapLogDto(PayrollAuditLog l)
	{
		return new PayrollAuditLogDto
		{
			Id = l.Id,
			Action = l.Action,
			FromStatus = l.FromStatus,
			ToStatus = l.ToStatus,
			Message = l.Message,
			ChangedByName = UserDisplay(l.ChangedByUser),
			CreatedAt = l.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
		};
	}

	private static PayrollDto MapDto(Payroll p, int auditLogCount = 0)
	{
		return new PayrollDto
		{
			Id = p.Id,
			StoreId = p.StoreId,
			StoreName = (p.Store?.Name ?? ""),
			Month = p.Month,
			Year = p.Year,
			StandardWorkDays = PayrollRules.GetStandardWorkDaysInMonth(p.Year, p.Month),
			Status = p.Status,
			TotalAmount = p.TotalAmount,
			TotalWorkedHours = (p.Details != null && p.Details.Count > 0) ? p.Details.Sum(d => d.WorkedHours) : 0m,
			TotalWorkedDays = (p.Details != null && p.Details.Count > 0) ? p.Details.Sum(d => d.WorkedDays) : 0m,
			EmployeeCount = p.Details?.Count ?? 0,
			ConfirmedEmployeeCount = p.Details?.Count(d => d.EmployeeConfirmStatus is "Confirmed" or "AutoConfirmed") ?? 0,
			PendingConfirmCount = p.Details?.Count(d => d.EmployeeConfirmStatus == "Pending") ?? 0,
			CreatedAt = p.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
			CreatedByName = UserDisplay(p.CreatedByUser),
			ApprovedAt = p.ApprovedAt?.ToString("yyyy-MM-dd HH:mm"),
			ApprovedByName = UserDisplay(p.ApprovedByUser),
			EmployeeConfirmDeadline = p.EmployeeConfirmDeadline?.ToString("yyyy-MM-dd HH:mm"),
			AuditLogCount = auditLogCount,
			Details = (p.Details ?? Array.Empty<PayrollDetail>()).Select((PayrollDetail d) => new PayrollDetailDto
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
				Allowances = (d.Allowances ?? new List<PayrollDetailAllowance>()).Select(a => new PayrollDetailAllowanceDto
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
			}).ToList()
		};
	}
}
