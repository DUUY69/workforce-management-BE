using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Attendance;

namespace WorkforceManagement.Api.Services;

public sealed partial class WfAssistantExecutor
{
    private async Task<UserStoreScope> ScopeAsync(WfAssistantExecutionContext ctx) =>
        new(_db, ctx.UserCtx.User);

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    // ── B: Chấm công sâu ─────────────────────────────────────────────────────

    private async Task<WfAssistantExecutionResult> AttendanceAbsentConfirmedAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL/admin tra vắng.", "/dashboard/attendance");
        var today = Today;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.Attendances.Include(a => a.Employee).Include(a => a.Store).AsNoTracking()
            .Where(a => a.WorkDate == today && a.Status == "Absent" && a.ReviewStatus == "Confirmed");
        if (storeIds != null) q = q.Where(a => storeIds.Contains(a.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(a => a.StoreId == ctx.StoreId.Value);
        var list = await q.Take(12).ToListAsync();
        if (list.Count == 0) return Ok("Hôm nay không có NV vắng đã xác nhận.", "/dashboard/attendance");
        var lines = list.Select(a => $"• {a.Employee?.FullName} — {a.Store?.Name}");
        return Ok($"Vắng đã xác nhận ({list.Count}):\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> AttendanceEarlyLeaveAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL tra tan sớm.", "/dashboard/attendance");
        var today = Today;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var regs = await _db.ShiftRegistrations.AsNoTracking()
            .Where(r => r.WorkDate == today && r.Status == "Approved")
            .Select(r => new { r.EmployeeId, r.EndTime }).ToListAsync();
        var endMap = regs.GroupBy(r => r.EmployeeId).ToDictionary(g => g.Key, g => g.Max(x => x.EndTime));
        var q = _db.Attendances.Include(a => a.Employee).Include(a => a.Store).AsNoTracking()
            .Where(a => a.WorkDate == today && a.CheckOut != null && a.Status == AttendanceStatuses.Worked);
        if (storeIds != null) q = q.Where(a => storeIds.Contains(a.StoreId));
        var list = await q.ToListAsync();
        var early = list.Where(a =>
        {
            if (!a.CheckOut.HasValue) return false;
            var end = endMap.TryGetValue(a.EmployeeId, out var et) ? et : new TimeOnly(22, 0);
            return a.CheckOut.Value < end.AddMinutes(-15);
        }).Take(10).ToList();
        if (early.Count == 0) return Ok("Không phát hiện tan sớm hôm nay.", "/dashboard/attendance");
        var lines = early.Select(a => $"• {a.Employee?.FullName} — ra {a.CheckOut:HH:mm}");
        return Ok($"Tan sớm ({early.Count}):\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> AttendanceFlaggedAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem ca bị cờ.", "/dashboard/attendance");
        var from = Today.AddDays(-7);
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.Attendances.Include(a => a.Employee).Include(a => a.Store).AsNoTracking()
            .Where(a => a.WorkDate >= from && a.FlaggedForReview);
        if (storeIds != null) q = q.Where(a => storeIds.Contains(a.StoreId));
        var list = await q.OrderByDescending(a => a.WorkDate).Take(10).ToListAsync();
        if (list.Count == 0) return Ok("7 ngày qua không có bản ghi bị cờ.", "/dashboard/attendance?flaggedOnly=1");
        var rows = list.Select(a => new WfAssistantRow
        {
            Title = $"{a.Employee?.FullName} · {a.WorkDate:dd/MM}",
            Subtitle = $"{a.Store?.Name} · sửa {a.EditCount} lần",
            Link = "/dashboard/attendance",
        }).ToList();
        return Ok($"Có {list.Count} bản ghi bị cờ:", "/dashboard/attendance?flaggedOnly=1", true, rows);
    }

    private async Task<WfAssistantExecutionResult> AttendanceHoursWorkedAsync(WfAssistantExecutionContext ctx)
    {
        var from = Today.AddDays(-6);
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.Attendances.AsNoTracking()
            .Where(a => a.WorkDate >= from && a.WorkDate <= Today && a.Status == AttendanceStatuses.Worked);
        if (ctx.UserCtx.Role == "Employee" && eid.HasValue) q = q.Where(a => a.EmployeeId == eid.Value);
        else if (eid.HasValue) q = q.Where(a => a.EmployeeId == eid.Value);
        if (storeIds != null) q = q.Where(a => storeIds.Contains(a.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(a => a.StoreId == ctx.StoreId.Value);
        var list = await q.ToListAsync();
        decimal hours = list.Sum(a =>
        {
            if (!a.CheckOut.HasValue) return 0;
            var span = a.CheckOut.Value.ToTimeSpan() - a.CheckIn.ToTimeSpan();
            if (span.TotalHours < 0) span += TimeSpan.FromHours(24);
            return (decimal)span.TotalHours + a.OvertimeHours;
        });
        var label = eid.HasValue ? "NV đích" : (ctx.StoreName != null ? ctx.StoreName : "phạm vi");
        return Ok($"7 ngày qua ({label}): **{hours:F1} giờ** công (+ OT đã ghi).", "/dashboard/attendance", hours > 0);
    }

    private async Task<WfAssistantExecutionResult> AttendanceCompareScheduledAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL so sánh ca vs thực tế.", "/dashboard/attendance");
        var today = Today;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();

        var missing = await OperationsDashboardService.GetMissingCheckInsAsync(_db, today, storeIds);
        var late = await OperationsDashboardService.GetLateArrivalsAsync(_db, today, storeIds);
        if (ctx.StoreId.HasValue)
        {
            missing = missing.Where(m => m.StoreId == ctx.StoreId.Value).ToList();
            late = late.Where(m => m.StoreId == ctx.StoreId.Value).ToList();
        }

        var mismatches = new List<string>();
        mismatches.AddRange(missing.Take(8).Select(m =>
            $"• {m.EmployeeName} — {m.StoreName} · ca {m.ScheduledStart} chưa chấm"));
        mismatches.AddRange(late.Take(8).Select(m =>
            $"• {m.EmployeeName} — {m.StoreName} · ca {m.ScheduledStart}, vào {m.ActualCheckIn}"));

        if (mismatches.Count == 0)
            return Ok("Hôm nay ca duyệt khớp chấm công (theo dashboard Vận hành).", "/dashboard/attendance", true);
        return Ok("Lệch ca / chấm công hôm nay:\n" + string.Join("\n", mismatches.Take(10)), "/dashboard/attendance", true);
    }

    private static WfAssistantExecutionResult AttendanceOpenReview(WfAssistantExecutionContext ctx) =>
        Ok("Mở **Chấm công** → lọc «chờ duyệt giờ» hoặc bản ghi bị cờ để xác nhận.", "/dashboard/attendance", true);

    private static WfAssistantExecutionResult AttendanceManualEntryHint(WfAssistantExecutionContext ctx) =>
        Ok("QL chấm hộ: **Chấm công** → chọn NV → **Thêm/Sửa** giờ (cần quyền quản lý).", "/dashboard/attendance", true);

    private async Task<WfAssistantExecutionResult> AttendanceStoreAlertsMonthAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem cảnh báo CH.", "/dashboard/attendance");
        var monthStart = new DateOnly(Today.Year, Today.Month, 1);
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.Attendances.AsNoTracking().Where(a => a.WorkDate >= monthStart && a.FlaggedForReview);
        if (storeIds != null) q = q.Where(a => storeIds.Contains(a.StoreId));
        var byStore = await q.GroupBy(a => a.StoreId).Select(g => new { StoreId = g.Key, Cnt = g.Count() })
            .OrderByDescending(x => x.Cnt).Take(8).ToListAsync();
        if (byStore.Count == 0) return Ok($"Tháng {Today.Month}: không có bản ghi bị cờ.", "/dashboard/attendance");
        var stores = await _db.Stores.AsNoTracking().Where(s => byStore.Select(b => b.StoreId).Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
        var lines = byStore.Select(b => $"• {stores.GetValueOrDefault(b.StoreId, "?")}: {b.Cnt} cờ");
        return Ok($"CH cần chú ý tháng {Today.Month}:\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> OperationsDashboardAlertsAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem cảnh báo vận hành.", "/dashboard/home");
        var dto = await OperationsDashboardService.BuildAsync(_db, Today,
            await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync(), ctx.StoreId);
        if (dto.Alerts.Count == 0) return Ok("Hôm nay không có cảnh báo vận hành.", "/dashboard/home");
        var lines = dto.Alerts.Take(6).Select(a => $"• [{a.Level}] {a.Message}");
        return Ok("Cảnh báo hôm nay:\n" + string.Join("\n", lines), "/dashboard/home", true);
    }

    // ── D: Phân ca sâu ───────────────────────────────────────────────────────

    private async Task<WfAssistantExecutionResult> ShiftRegsByEmployeeAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId;
        if (!eid.HasValue && ctx.UserCtx.EmployeeId.HasValue) eid = ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Anh/chị nói rõ tên NV (vd: «lịch ca Oanh tuần này»).", "/dashboard/shift-registrations");
        var from = Today;
        var to = from.AddDays(6);
        var emp = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eid.Value);
        var list = await _db.ShiftRegistrations.Include(r => r.Store).AsNoTracking()
            .Where(r => r.EmployeeId == eid.Value && r.WorkDate >= from && r.WorkDate <= to && r.Status != "Cancelled")
            .OrderBy(r => r.WorkDate).ThenBy(r => r.StartTime).Take(14).ToListAsync();
        if (list.Count == 0) return Ok($"{emp?.FullName ?? "NV"}: tuần này chưa có ca.", "/dashboard/shift-registrations");
        var lines = list.Select(r => $"• {r.WorkDate:dd/MM} {r.Store?.Name} {r.StartTime:HH:mm}–{r.EndTime:HH:mm} ({r.Status})");
        return Ok($"Lịch {emp?.FullName}:\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> ShiftRegsByStoreDayAsync(WfAssistantExecutionContext ctx)
    {
        if (!ctx.StoreId.HasValue) return Ok("Anh/chị nói rõ CH + ngày (vd: «Q7 ngày mai ai làm»).", "/dashboard/shift-registrations");
        var day = Today;
        var list = await _db.ShiftRegistrations.Include(r => r.Employee).AsNoTracking()
            .Where(r => r.StoreId == ctx.StoreId.Value && r.WorkDate == day && r.Status == "Approved")
            .OrderBy(r => r.StartTime).ToListAsync();
        var storeName = ctx.StoreName ?? (await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == ctx.StoreId))?.Name ?? "CH";
        if (list.Count == 0) return Ok($"{storeName} {day:dd/MM}: chưa có ca duyệt.", "/dashboard/shift-registrations");
        var lines = list.Select(r => $"• {r.Employee?.FullName} {r.StartTime:HH:mm}–{r.EndTime:HH:mm}");
        return Ok($"{storeName} {day:dd/MM}:\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> ShiftRegsRejectedAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem ca từ chối.", "/dashboard/shift-registrations");
        var from = Today.AddDays(-7);
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.ShiftRegistrations.Include(r => r.Employee).Include(r => r.Store).AsNoTracking()
            .Where(r => r.Status == "Rejected" && r.WorkDate >= from);
        if (storeIds != null) q = q.Where(r => storeIds.Contains(r.StoreId));
        var list = await q.OrderByDescending(r => r.WorkDate).Take(10).ToListAsync();
        if (list.Count == 0) return Ok("7 ngày qua không có ca từ chối.", "/dashboard/shift-registrations");
        var lines = list.Select(r => $"• {r.Employee?.FullName} {r.WorkDate:dd/MM} {r.Store?.Name}");
        return Ok($"Ca từ chối ({list.Count}):\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> ShiftStaffingSummaryAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem nhân sự ca.", "/dashboard/shift-registrations");
        var today = Today;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var staffing = await OperationsDashboardService.GetStoreStaffingAsync(_db, today, storeIds);
        if (ctx.StoreId.HasValue)
            staffing = staffing.Where(s => s.StoreId == ctx.StoreId.Value).ToList();
        var lines = staffing.Take(10).Select(s => $"• {s.StoreName}: {s.ApprovedCount}/{s.RequiredCount} NV");
        return Ok($"Nhân sự ca hôm nay:\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> ShiftStaffingOverstaffedAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem dư nhân sự.", "/dashboard/shift-registrations");
        var today = Today;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var staffing = await OperationsDashboardService.GetStoreStaffingAsync(_db, today, storeIds);
        var over = staffing.Where(s => s.ApprovedCount > s.RequiredCount).Take(8).ToList();
        if (over.Count == 0) return Ok("Không có CH dư nhân sự hôm nay.", "/dashboard/shift-registrations");
        var lines = over.Select(s => $"• {s.StoreName}: {s.ApprovedCount}/{s.RequiredCount} NV");
        return Ok("CH dư nhân sự:\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private static WfAssistantExecutionResult ShiftBlocksMergedHint(WfAssistantExecutionContext ctx) =>
        Ok("Ca full ngày có thể **gộp hiển thị** 1 khối trên lưới — giờ thực tế vẫn theo từng đăng ký. Xem chi tiết trên **Phân ca**.", "/dashboard/shift-registrations", true);

    // ── C: Lương + NV ────────────────────────────────────────────────────────

    private async Task<WfAssistantExecutionResult> PayrollDetailEmployeeAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV (vd: «phiếu lương Lan tháng 6»).", "/dashboard/payroll");
        var now = DateTime.Now;
        var detail = await _db.PayrollDetails.Include(d => d.Payroll).ThenInclude(p => p!.Store).Include(d => d.Employee).AsNoTracking()
            .Where(d => d.EmployeeId == eid.Value && d.Payroll!.Month == now.Month && d.Payroll.Year == now.Year)
            .OrderByDescending(d => d.Id).FirstOrDefaultAsync();
        if (detail == null) return Ok("Chưa có phiếu lương tháng này.", "/dashboard/payroll");
        var reply = $"Phiếu lương {detail.Employee?.FullName} {now.Month}/{now.Year}:\n"
            + $"• Giờ: {detail.WorkedHours:F1}h · OT: {detail.OvertimeHours:F1}h\n"
            + $"• Gross: {detail.GrossSalary:N0}đ · Trừ: {detail.Deduction:N0}đ · BH: {detail.InsuranceDeduction:N0}đ\n"
            + $"• Thực lĩnh: **{detail.NetSalary:N0}đ**";
        return Ok(reply, "/dashboard/payroll", true);
    }

    private async Task<WfAssistantExecutionResult> PayrollDeductionInsuranceAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/payroll");
        var now = DateTime.Now;
        var detail = await _db.PayrollDetails.AsNoTracking()
            .Include(d => d.Payroll).Include(d => d.Employee)
            .Where(d => d.EmployeeId == eid.Value && d.Payroll!.Month == now.Month)
            .OrderByDescending(d => d.Id).FirstOrDefaultAsync();
        if (detail == null) return Ok("Chưa có phiếu lương tháng này.", "/dashboard/payroll");
        return Ok($"{detail.Employee?.FullName}: trừ BH **{detail.InsuranceDeduction:N0}đ**, tổng khấu trừ {detail.Deduction:N0}đ.", "/dashboard/payroll", true);
    }

    private async Task<WfAssistantExecutionResult> PayrollEstimatedMonthAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        var from = new DateOnly(Today.Year, Today.Month, 1);
        var q = _db.Attendances.AsNoTracking()
            .Where(a => a.WorkDate >= from && a.Status == AttendanceStatuses.Worked);
        if (eid.HasValue) q = q.Where(a => a.EmployeeId == eid.Value);
        else if (ctx.UserCtx.Role == "Employee" && ctx.UserCtx.EmployeeId.HasValue)
            q = q.Where(a => a.EmployeeId == ctx.UserCtx.EmployeeId.Value);
        else return Ok("NV hỏi «lương dự kiến tháng này của em».", "/dashboard/payroll");
        var list = await q.ToListAsync();
        decimal hours = list.Sum(a => a.OvertimeHours + (a.CheckOut.HasValue ? Math.Max(0, (decimal)(a.CheckOut.Value.ToTimeSpan() - a.CheckIn.ToTimeSpan()).TotalHours) : 0));
        var coef = await _db.SalaryCoefficients.AsNoTracking()
            .Where(c => c.EmployeeId == (eid ?? ctx.UserCtx.EmployeeId)!.Value && c.EffectiveFrom <= Today)
            .OrderByDescending(c => c.EffectiveFrom).FirstOrDefaultAsync();
        var rate = coef?.BaseSalaryPerHour ?? 0;
        var est = hours * rate * (coef?.Coefficient ?? 1);
        return Ok($"Dự kiến tháng {Today.Month} (theo giờ đã chấm): ~**{est:N0}đ** ({hours:F1}h × {rate:N0}đ/h).", "/dashboard/payroll", hours > 0);
    }

    private async Task<WfAssistantExecutionResult> PayrollHoursBasisAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/payroll");
        var from = Today.AddDays(-30);
        var byStore = await _db.Attendances.AsNoTracking()
            .Where(a => a.EmployeeId == eid.Value && a.WorkDate >= from && a.Status == AttendanceStatuses.Worked)
            .GroupBy(a => a.StoreId).Select(g => new { StoreId = g.Key, Days = g.Count() }).ToListAsync();
        if (byStore.Count == 0) return Ok("30 ngày qua chưa có chấm công.", "/dashboard/payroll");
        var stores = await _db.Stores.AsNoTracking().Where(s => byStore.Select(b => b.StoreId).Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
        var lines = byStore.Select(b => $"• {stores.GetValueOrDefault(b.StoreId, "?")}: {b.Days} ngày");
        return Ok("Giờ/lương theo CH (30 ngày):\n" + string.Join("\n", lines), "/dashboard/payroll", true);
    }

    private async Task<WfAssistantExecutionResult> EmployeeDetailAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ tên/mã NV.", "/dashboard/employees");
        var e = await _db.Employees.Include(x => x.PrimaryStore).AsNoTracking().FirstOrDefaultAsync(x => x.Id == eid.Value);
        if (e == null) return Ok("Không tìm thấy NV.", "/dashboard/employees");
        return Ok($"**{e.FullName}** ({e.EmployeeCode})\n• CH chính: {e.PrimaryStore?.Name ?? "—"}\n• Điện thoại: {e.Phone ?? "—"}\n• Vào làm: {e.StartDate:dd/MM/yyyy}", "/dashboard/employees", true);
    }

    private async Task<WfAssistantExecutionResult> EmployeeSalaryGradeAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/employees");
        var coef = await _db.SalaryCoefficients.AsNoTracking()
            .Where(c => c.EmployeeId == eid.Value && c.EffectiveFrom <= Today)
            .OrderByDescending(c => c.EffectiveFrom).FirstOrDefaultAsync();
        if (coef == null) return Ok("Chưa có hệ số lương.", "/dashboard/employees");
        return Ok($"Hệ số hiện tại: **{coef.Coefficient}** · {coef.BaseSalaryPerHour:N0}đ/h · từ {coef.EffectiveFrom:dd/MM/yyyy}", "/dashboard/employees", true);
    }

    private async Task<WfAssistantExecutionResult> EmployeePrimaryStoreAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/employees");
        var e = await _db.Employees.Include(x => x.PrimaryStore).AsNoTracking().FirstOrDefaultAsync(x => x.Id == eid.Value);
        return Ok(e?.PrimaryStore != null ? $"{e.FullName} — CH chính: **{e.PrimaryStore.Name}**" : "NV chưa gán CH chính.", "/dashboard/employees", e?.PrimaryStore != null);
    }

    private async Task<WfAssistantExecutionResult> EmployeeInsuranceConfigAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/employees");
        var ins = await _db.EmployeeInsurances.AsNoTracking().FirstOrDefaultAsync(i => i.EmployeeId == eid.Value);
        if (ins == null || ins.Mode == "None") return Ok("NV chưa cấu hình BH.", "/dashboard/employees");
        return Ok($"BH: **{ins.Mode}** · {ins.MonthlyPremium:N0}đ/tháng", "/dashboard/employees", true);
    }

    private async Task<WfAssistantExecutionResult> EmployeeBankInfoAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/employees");
        var e = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == eid.Value);
        if (e == null || string.IsNullOrWhiteSpace(e.BankAccountNo)) return Ok("Chưa có TK ngân hàng.", "/dashboard/employees");
        var masked = e.BankAccountNo.Length > 4 ? "****" + e.BankAccountNo[^4..] : "****";
        return Ok($"TK: {masked} · {e.BankName ?? "—"} · {e.BankAccountName ?? e.FullName}", "/dashboard/employees", true);
    }

    private async Task<WfAssistantExecutionResult> AnnouncementsListAsync(WfAssistantExecutionContext ctx)
    {
        var visible = await AnnouncementVisibility.QueryAsync(_db, ctx.UserCtx.User, activeOnly: true);
        var list = await visible
            .OrderByDescending(a => a.CreatedAt).Take(5).ToListAsync();
        if (list.Count == 0) return Ok("Không có thông báo.", "/dashboard/announcements");
        var lines = list.Select(a => $"• {a.Title}");
        return Ok("Thông báo:\n" + string.Join("\n", lines), "/dashboard/announcements", true);
    }

    private async Task<WfAssistantExecutionResult> ConfigShiftsHintAsync(WfAssistantExecutionContext ctx)
    {
        var count = await _db.ShiftTemplates.AsNoTracking().CountAsync(t => t.IsActive);
        return Ok($"Hệ thống có **{count}** khung ca đang dùng. Sửa tại **Cấu hình → Ca làm**.", "/dashboard/admin-config", true);
    }

    private async Task<WfAssistantExecutionResult> ConfigSalaryGradesHintAsync(WfAssistantExecutionContext ctx)
    {
        var count = await _db.SalaryGrades.AsNoTracking().CountAsync(g => g.IsActive);
        return Ok($"Có **{count}** bậc lương. Xem **Cấu hình → Bậc lương**.", "/dashboard/admin-config", true);
    }

    private async Task<WfAssistantExecutionResult> DeliveryAllowancesAsync(WfAssistantExecutionContext ctx)
    {
        var count = await _db.DeliveryAllowances.AsNoTracking().CountAsync();
        return Ok(count > 0 ? $"Có {count} mức phụ cấp giao hàng trong cấu hình." : "Chưa cấu hình phụ cấp giao hàng.", "/dashboard/admin-config", count > 0);
    }

    // ── 7 skill còn lại — hoàn thiện catalog ─────────────────────────────────

    private async Task<WfAssistantExecutionResult> ShiftAlertProactiveAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL/admin xem cảnh báo ca.", "/dashboard/shift-registrations");
        var today = Today;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var lines = new List<string>();

        var pending = await _db.ShiftRegistrations.AsNoTracking().CountAsync(r =>
            r.Status == "Pending" && (storeIds == null || storeIds.Contains(r.StoreId)));
        if (pending > 0) lines.Add($"• {pending} ca chờ duyệt");

        var understaffed = await OperationsDashboardService.GetUnderstaffedStoresAsync(_db, today, storeIds);
        if (understaffed.Count > 0) lines.Add($"• {understaffed.Count} CH thiếu nhân sự hôm nay");

        if (lines.Count == 0) return Ok("Không có cảnh báo ca hôm nay.", "/dashboard/shift-registrations");
        return Ok("Cảnh báo ca:\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> AttendanceAlertProactiveAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem cảnh báo chấm công.", "/dashboard/attendance");
        var today = Today;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var lines = new List<string>();

        var missingList = await OperationsDashboardService.GetMissingCheckInsAsync(_db, today, storeIds);
        var missingIn = missingList.Count;
        if (missingIn > 0) lines.Add($"• {missingIn} NV chưa check-in");

        var lateList = await OperationsDashboardService.GetLateArrivalsAsync(_db, today, storeIds);
        if (lateList.Count > 0) lines.Add($"• {lateList.Count} NV đi trễ");

        var forgotList = await OperationsDashboardService.GetForgotCheckoutsAsync(_db, today, storeIds);
        var missingOut = forgotList.Count;
        if (missingOut > 0) lines.Add($"• {missingOut} NV quên checkout");

        var qFlag = _db.Attendances.AsNoTracking().Where(a => a.WorkDate == today && a.FlaggedForReview);
        if (storeIds != null) qFlag = qFlag.Where(a => storeIds.Contains(a.StoreId));
        var flagged = await qFlag.CountAsync();
        if (flagged > 0) lines.Add($"• {flagged} bản ghi bị cờ");

        var qRev = _db.Attendances.AsNoTracking().Where(a => a.WorkDate == today && a.ReviewStatus == "PendingReview");
        if (storeIds != null) qRev = qRev.Where(a => storeIds.Contains(a.StoreId));
        var pendingRev = await qRev.CountAsync();
        if (pendingRev > 0) lines.Add($"• {pendingRev} chờ QL xác nhận giờ");

        if (lines.Count == 0) return Ok("Không có cảnh báo chấm công hôm nay.", "/dashboard/attendance");
        return Ok("Cảnh báo chấm công:\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> AttendanceStoreAlertLevelAsync(WfAssistantExecutionContext ctx)
    {
        if (!ctx.StoreId.HasValue) return Ok("Nói rõ CH (vd: «Q7 tháng này ổn không chấm công»).", "/dashboard/attendance");
        var monthStart = new DateOnly(Today.Year, Today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var stats = await _db.Attendances.AsNoTracking()
            .Where(a => a.StoreId == ctx.StoreId.Value && a.WorkDate >= monthStart && a.WorkDate <= monthEnd)
            .GroupBy(a => 1)
            .Select(g => new { Flagged = g.Count(x => x.FlaggedForReview), Edits = g.Sum(x => x.EditCount) })
            .FirstOrDefaultAsync();
        var flagged = stats?.Flagged ?? 0;
        var edits = stats?.Edits ?? 0;
        var (level, label) = ClassifyStoreAlert(flagged, edits);
        var name = ctx.StoreName ?? (await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == ctx.StoreId))?.Name ?? "CH";
        return Ok($"{name} tháng {Today.Month}: **{label}** ({level})\n• Bị cờ: {flagged} · Sửa giờ: {edits} lần", "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> AttendanceEditCountHighAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem CH sửa giờ nhiều.", "/dashboard/attendance");
        var from = Today.AddDays(-7);
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.Attendances.AsNoTracking().Where(a => a.WorkDate >= from);
        if (storeIds != null) q = q.Where(a => storeIds.Contains(a.StoreId));
        var byStore = await q.GroupBy(a => a.StoreId)
            .Select(g => new { StoreId = g.Key, Edits = g.Sum(x => x.EditCount) })
            .Where(x => x.Edits >= 3)
            .OrderByDescending(x => x.Edits)
            .Take(8)
            .ToListAsync();
        if (byStore.Count == 0) return Ok("7 ngày qua không có CH sửa giờ bất thường.", "/dashboard/attendance");
        var stores = await _db.Stores.AsNoTracking().Where(s => byStore.Select(b => b.StoreId).Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Name);
        var lines = byStore.Select(b => $"• {stores.GetValueOrDefault(b.StoreId, "?")}: {b.Edits} lần sửa");
        return Ok("CH sửa giờ nhiều (7 ngày):\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> EmployeeInsuranceSelfReportAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("BC BH tự trả dành cho QL/admin.", "/dashboard/employees");
        var year = Today.Year;
        var month = Today.Month;
        var q = _db.EmployeeInsuranceExpenses.Include(x => x.Employee).AsNoTracking()
            .Where(x => x.Year == year && x.Month == month);
        var list = await q.OrderBy(x => x.Employee!.FullName).Take(15).ToListAsync();
        if (list.Count == 0) return Ok($"Tháng {month}/{year}: chưa có chi phí BH tự trả.", "/dashboard/reports");
        var total = list.Sum(x => x.Amount);
        var lines = list.Take(8).Select(x => $"• {x.Employee?.FullName}: {x.Amount:N0}đ");
        return Ok($"BH tự trả {month}/{year} — {list.Count} NV, tổng {total:N0}đ:\n" + string.Join("\n", lines), "/dashboard/reports", true);
    }

    private async Task<WfAssistantExecutionResult> ConfigStoresSettingsAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL/admin xem cấu hình CH.", "/dashboard/stores");
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.Stores.AsNoTracking().Where(s => s.IsActive);
        if (ctx.StoreId.HasValue) q = q.Where(s => s.Id == ctx.StoreId.Value);
        else if (storeIds != null) q = q.Where(s => storeIds.Contains(s.Id));
        var list = await q.OrderBy(s => s.Name).Take(8).ToListAsync();
        if (list.Count == 0) return Ok("Không tìm thấy cửa hàng.", "/dashboard/stores");
        var lines = list.Select(s =>
            $"• {s.Name}: cần **{s.RequiredStaffPerDay}** NV/ngày · đăng ký trước **{s.RegistrationHorizonDays}** ngày · OT ×{s.OvertimeRateMultiplier}");
        return Ok("Cấu hình CH:\n" + string.Join("\n", lines), "/dashboard/stores", true);
    }

    private static (string Level, string Label) ClassifyStoreAlert(int flagged, int edits)
    {
        if (flagged >= 3 || edits >= 8) return ("problem", "Cần kiểm tra");
        if (flagged >= 1 || edits >= 3) return ("warning", "Theo dõi");
        return ("ok", "Ổn");
    }
}
