using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Attendance;
using WorkforceManagement.Api.Models.Dashboard;
using WorkforceManagement.Api.Models.Payroll;

namespace WorkforceManagement.Api.Services;

public sealed partial class WfAssistantExecutor
{
    private readonly AppDbContext _db;
    private readonly PayrollService _payroll;

    public WfAssistantExecutor(AppDbContext db, PayrollService payroll)
    {
        _db = db;
        _payroll = payroll;
    }

    public async Task<string> GetDestructivePreviewAsync(WfAssistantExecutionContext ctx) =>
        (ctx.Skill.Handler ?? ctx.Skill.Id) switch
        {
            "action_approve_shifts" => await ApproveShiftsPreviewAsync(ctx),
            "action_run_payroll" => await RunPayrollPreviewAsync(ctx),
            _ => $"Anh/chị xác nhận thực hiện «{ctx.Skill.Name}»?",
        };

    public async Task<WfAssistantExecutionResult> ExecuteAsync(WfAssistantExecutionContext ctx)
    {
        var handler = (ctx.Skill.Handler ?? ctx.Skill.Id).Trim();
        return handler switch
        {
            "help_capabilities" => HelpCapabilities(ctx),
            "nav_open_page" => NavOpenPage(ctx),
            "attendance_my_today" => await AttendanceMyTodayAsync(ctx),
            "attendance_late_arrival" => await AttendanceLateAsync(ctx),
            "attendance_missing_checkin" => await MissingCheckinAsync(ctx),
            "attendance_missing_checkout" => await MissingCheckoutAsync(ctx),
            "attendance_day_board" => AttendanceDayBoard(ctx),
            "attendance_pending_review" => await PendingReviewAsync(ctx),
            "attendance_list" => await AttendanceListAsync(ctx),
            "shift_regs_pending_approval" => await PendingShiftsAsync(ctx),
            "shift_regs_list" => await ShiftRegsListAsync(ctx),
            "shift_regs_approved_today" => await ShiftApprovedTodayAsync(ctx),
            "shift_my_today" => await ShiftMyTodayAsync(ctx),
            "shift_my_week" => await ShiftMyWeekAsync(ctx),
            "shift_staffing_understaffed" => await UnderstaffedAsync(ctx),
            "shift_manager_assigned_stores" => await ManagerStoresAsync(ctx),
            "shift_auto_schedule_hint" => AutoScheduleHint(ctx),
            "shift_registration_horizon" => await RegistrationHorizonAsync(ctx),
            "payroll_my_history" => await PayrollMyHistoryAsync(ctx),
            "payroll_list_by_store" => await PayrollListByStoreAsync(ctx),
            "payroll_status" => await PayrollStatusAsync(ctx),
            "employee_list" => await EmployeeListAsync(ctx),
            "operations_dashboard_kpi" => await OperationsKpiAsync(ctx),
            "action_approve_shifts" => await ActionApproveShiftsAsync(ctx),
            "action_review_attendance" => ActionReviewAttendance(ctx),
            "announcements_unread" => await AnnouncementsUnreadAsync(ctx),
            "attendance_absent_confirmed" => await AttendanceAbsentConfirmedAsync(ctx),
            "attendance_early_leave" => await AttendanceEarlyLeaveAsync(ctx),
            "attendance_flagged_records" => await AttendanceFlaggedAsync(ctx),
            "attendance_hours_worked" => await AttendanceHoursWorkedAsync(ctx),
            "attendance_compare_scheduled_vs_actual" => await AttendanceCompareScheduledAsync(ctx),
            "attendance_open_review" => AttendanceOpenReview(ctx),
            "attendance_manual_entry_hint" => AttendanceManualEntryHint(ctx),
            "attendance_store_alerts_month" => await AttendanceStoreAlertsMonthAsync(ctx),
            "operations_dashboard_alerts" => await OperationsDashboardAlertsAsync(ctx),
            "shift_regs_by_employee" => await ShiftRegsByEmployeeAsync(ctx),
            "shift_regs_by_store_day" => await ShiftRegsByStoreDayAsync(ctx),
            "shift_regs_rejected" => await ShiftRegsRejectedAsync(ctx),
            "shift_staffing_summary" => await ShiftStaffingSummaryAsync(ctx),
            "shift_staffing_overstaffed" => await ShiftStaffingOverstaffedAsync(ctx),
            "shift_blocks_merged_display" => ShiftBlocksMergedHint(ctx),
            "payroll_detail_employee" => await PayrollDetailEmployeeAsync(ctx),
            "payroll_deduction_insurance" => await PayrollDeductionInsuranceAsync(ctx),
            "payroll_estimated_month" => await PayrollEstimatedMonthAsync(ctx),
            "payroll_hours_basis" => await PayrollHoursBasisAsync(ctx),
            "employee_detail" => await EmployeeDetailAsync(ctx),
            "employee_salary_grade" => await EmployeeSalaryGradeAsync(ctx),
            "employee_primary_store" => await EmployeePrimaryStoreAsync(ctx),
            "employee_insurance_config" => await EmployeeInsuranceConfigAsync(ctx),
            "employee_bank_info" => await EmployeeBankInfoAsync(ctx),
            "announcements_list" => await AnnouncementsListAsync(ctx),
            "config_shifts_definitions" => await ConfigShiftsHintAsync(ctx),
            "config_salary_grades" => await ConfigSalaryGradesHintAsync(ctx),
            "delivery_allowances" => await DeliveryAllowancesAsync(ctx),
            "shift_alert_proactive" => await ShiftAlertProactiveAsync(ctx),
            "attendance_alert_proactive" => await AttendanceAlertProactiveAsync(ctx),
            "attendance_store_alert_level" => await AttendanceStoreAlertLevelAsync(ctx),
            "attendance_edit_count_high" => await AttendanceEditCountHighAsync(ctx),
            "employee_insurance_self_report" => await EmployeeInsuranceSelfReportAsync(ctx),
            "config_stores_settings" => await ConfigStoresSettingsAsync(ctx),
            "action_run_payroll" => await ActionRunPayrollAsync(ctx),
            "camera_stores_active" => await CameraStoresActiveAsync(ctx),
            "camera_recognition_history" => await CameraRecognitionHistoryAsync(ctx),
            "camera_recognition_today" => await CameraRecognitionTodayAsync(ctx),
            "employee_face_status" => await EmployeeFaceStatusAsync(ctx),
            "employee_face_not_registered" => await EmployeeFaceNotRegisteredAsync(ctx),
            "employee_work_experience" => await EmployeeWorkExperienceAsync(ctx),
            "config_insurance_rates" => await ConfigInsuranceRatesAsync(ctx),
            "employee_salary_coefficient_history" => await EmployeeSalaryCoefficientHistoryAsync(ctx),
            _ => GenericFallback(ctx),
        };
    }

    private static WfAssistantExecutionResult HelpCapabilities(WfAssistantExecutionContext ctx)
    {
        var lines = new List<string> { "Em có thể giúp anh/chị:" };
        if (ctx.UserCtx.Role == "Employee")
        {
            lines.AddRange([
                "• «hôm nay em chấm chưa» — chấm công của tôi",
                "• «ca hôm nay của em» — lịch ca hôm nay",
                "• «lịch tuần này của em»",
                "• «lương tháng trước của em»",
            ]);
        }
        else
        {
            lines.AddRange([
                "• Chấm công: trễ, vắng, chưa check-in/out, bị cờ, tan sớm, so sánh ca vs thực tế",
                "• Phân ca: chờ duyệt, từ chối, thiếu/dư nhân sự, lịch 1 NV, ca CH 1 ngày, **duyệt hàng loạt**",
                "• Lương: bảng lương CH, phiếu NV, **tính lương**, BH tự trả",
                "• NV: hồ sơ, bậc lương, BH, STK, **khuôn mặt**, kinh nghiệm, lịch sử hệ số",
                "• Camera AI: CH bật camera, nhận diện hôm nay/lịch sử",
                "• Cấu hình: khung ca, bậc lương, CH, mức BH hệ thống",
                "• «bạn có thể làm gì» — xem danh sách này",
            ]);
        }
        return Ok(string.Join("\n", lines), "/dashboard/home", true);
    }

    private static WfAssistantExecutionResult NavOpenPage(WfAssistantExecutionContext ctx)
    {
        var q = WfAssistantText.Normalize(ctx.Message);
        string url = "/dashboard/home";
        string label = "Trang chủ";
        if (WfAssistantText.ContainsAny(q, "cham cong", "check in", "checkin", "diem danh"))
        { url = "/dashboard/attendance"; label = "Chấm công"; }
        else if (WfAssistantText.ContainsAny(q, "phan ca", "dang ky ca", "lich ca", "ca lam"))
        { url = "/dashboard/shift-registrations"; label = "Phân ca"; }
        else if (WfAssistantText.ContainsAny(q, "luong", "bang luong", "payroll"))
        { url = "/dashboard/payroll"; label = "Bảng lương"; }
        else if (WfAssistantText.ContainsAny(q, "nhan vien", "nv "))
        { url = "/dashboard/employees"; label = "Nhân viên"; }
        else if (WfAssistantText.ContainsAny(q, "cua hang", "cua hang"))
        { url = "/dashboard/stores"; label = "Cửa hàng"; }
        else if (WfAssistantText.ContainsAny(q, "camera", "nhan dien"))
        { url = "/dashboard/cameras"; label = "Camera AI"; }
        else if (WfAssistantText.ContainsAny(q, "thong bao", "announcement"))
        { url = "/dashboard/announcements"; label = "Thông báo"; }
        else if (WfAssistantText.ContainsAny(q, "cau hinh", "config"))
        { url = "/dashboard/admin-config"; label = "Cấu hình"; }
        return Ok($"Em mở trang **{label}** cho anh/chị.", url, true);
    }

    private async Task<WfAssistantExecutionResult> AttendanceMyTodayAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee" && ctx.UserCtx.EmployeeId == null)
            return Ok("Tài khoản chưa liên kết nhân viên.", "/dashboard/profile");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var q = _db.Attendances.Include(a => a.Store).AsNoTracking().Where(a => a.WorkDate == today);
        if (ctx.UserCtx.Role == "Employee" && ctx.UserCtx.EmployeeId.HasValue)
            q = q.Where(a => a.EmployeeId == ctx.UserCtx.EmployeeId.Value);
        if (ctx.StoreId.HasValue)
            q = q.Where(a => a.StoreId == ctx.StoreId.Value);

        var list = await q.OrderByDescending(a => a.CheckIn).Take(8).ToListAsync();
        if (list.Count == 0)
            return Ok("Hôm nay chưa có bản ghi chấm công.", "/dashboard/attendance");

        var lines = list.Select(a =>
            $"• {a.Store?.Name ?? "CH"} — {AttendanceStatuses.Label(a.Status)} — vào {a.CheckIn:HH:mm} ra {(a.CheckOut?.ToString("HH:mm") ?? "chưa ra")}");
        return Ok("Chấm công hôm nay:\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> AttendanceLateAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Tra «ai trễ» dành cho quản lý/admin.", "/dashboard/attendance");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();

        var late = await OperationsDashboardService.GetLateArrivalsAsync(_db, today, storeIds);
        if (ctx.StoreId.HasValue)
            late = late.Where(m => m.StoreId == ctx.StoreId.Value).ToList();

        if (late.Count == 0)
            return Ok("Hôm nay không ai đi trễ (so với ca đã duyệt).", "/dashboard/attendance");

        var lines = late.Take(15).Select(m =>
            $"• {m.EmployeeName} — {m.StoreName} · ca {m.ScheduledStart}, vào {m.ActualCheckIn}");
        return Ok($"Ai trễ hôm nay ({late.Count}):\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> MissingCheckinAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Hỏi quản lý hoặc admin về CH chưa check-in.", "/dashboard/attendance");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();

        var missing = await OperationsDashboardService.GetMissingCheckInsAsync(_db, today, storeIds);
        if (ctx.StoreId.HasValue)
            missing = missing.Where(m => m.StoreId == ctx.StoreId.Value).ToList();

        if (missing.Count == 0)
            return Ok("Không có NV nào quá giờ ca mà chưa check-in (theo ca đã duyệt hôm nay).", "/dashboard/attendance");

        var lines = missing.Take(15).Select(m =>
            $"• {m.EmployeeName} — {m.StoreName} · {m.ScheduledStart}–{m.ScheduledEnd}");
        return Ok($"Chưa check-in ({missing.Count}):\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private async Task<WfAssistantExecutionResult> MissingCheckoutAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Tra «quên checkout» dành cho quản lý.", "/dashboard/attendance");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();

        var forgot = await OperationsDashboardService.GetForgotCheckoutsAsync(_db, today, storeIds);
        if (ctx.StoreId.HasValue)
            forgot = forgot.Where(m => m.StoreId == ctx.StoreId.Value).ToList();

        if (forgot.Count == 0)
            return Ok("Không có NV nào quên checkout (đã qua giờ ca mà chưa tan ca).", "/dashboard/attendance");

        var lines = forgot.Take(15).Select(m =>
            $"• {m.EmployeeName} — {m.StoreName} · vào {m.CheckInTime}, ca đến {m.ScheduledEnd}");
        return Ok($"Quên checkout ({forgot.Count}):\n" + string.Join("\n", lines), "/dashboard/attendance", true);
    }

    private static WfAssistantExecutionResult AttendanceDayBoard(WfAssistantExecutionContext ctx) =>
        Ok("Mở bảng chấm công ngày để xem chi tiết từng NV và ca.", "/dashboard/attendance", true);

    private async Task<WfAssistantExecutionResult> PendingReviewAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Chỉ quản lý/admin xem bản ghi chờ duyệt.", "/dashboard/attendance");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();

        var q = _db.Attendances.Include(a => a.Employee).Include(a => a.Store).AsNoTracking()
            .Where(a => a.WorkDate == today && a.ReviewStatus == "PendingReview");
        if (storeIds != null) q = q.Where(a => storeIds.Contains(a.StoreId));

        var list = await q.Take(12).ToListAsync();
        if (list.Count == 0)
            return Ok("Không có bản ghi chấm công chờ duyệt hôm nay.", "/dashboard/attendance");

        var rows = list.Select(a => new WfAssistantRow
        {
            Title = $"{a.Employee?.FullName} · {a.Store?.Name}",
            Subtitle = $"Vào {a.CheckIn:HH:mm} — chờ QL xác nhận",
            Link = "/dashboard/attendance",
        }).ToList();
        return Ok($"Có {list.Count} bản ghi chờ duyệt:", "/dashboard/attendance", true, rows);
    }

    private async Task<WfAssistantExecutionResult> AttendanceListAsync(WfAssistantExecutionContext ctx)
    {
        var from = DateOnly.FromDateTime(DateTime.Now).AddDays(-7);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();

        var q = _db.Attendances.Include(a => a.Employee).Include(a => a.Store).AsNoTracking()
            .Where(a => a.WorkDate >= from);
        if (ctx.UserCtx.Role == "Employee" && ctx.UserCtx.EmployeeId.HasValue)
            q = q.Where(a => a.EmployeeId == ctx.UserCtx.EmployeeId.Value);
        if (storeIds != null) q = q.Where(a => storeIds.Contains(a.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(a => a.StoreId == ctx.StoreId.Value);

        var count = await q.CountAsync();
        return Ok($"7 ngày gần nhất có {count} bản ghi chấm công. Mở trang để lọc chi tiết.", "/dashboard/attendance", count > 0);
    }

    private async Task<WfAssistantExecutionResult> PendingShiftsAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("«Ca chờ duyệt» dành cho quản lý.", "/dashboard/shift-registrations");

        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();
        var q = _db.ShiftRegistrations.Include(r => r.Employee).Include(r => r.Store).AsNoTracking()
            .Where(r => r.Status == "Pending");
        if (storeIds != null) q = q.Where(r => storeIds.Contains(r.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(r => r.StoreId == ctx.StoreId.Value);

        var list = await q.OrderBy(r => r.WorkDate).ThenBy(r => r.StartTime).Take(12).ToListAsync();
        if (list.Count == 0)
            return Ok("Không có ca chờ duyệt.", "/dashboard/shift-registrations");

        var rows = list.Select(r => new WfAssistantRow
        {
            Title = $"{r.Employee?.FullName} · {r.WorkDate:dd/MM}",
            Subtitle = $"{r.Store?.Name} · {r.StartTime:HH:mm}–{r.EndTime:HH:mm}",
            Link = "/dashboard/shift-registrations",
        }).ToList();
        return Ok($"Có {list.Count} ca chờ duyệt:", "/dashboard/shift-registrations", true, rows);
    }

    private async Task<WfAssistantExecutionResult> ShiftRegsListAsync(WfAssistantExecutionContext ctx)
    {
        var from = DateOnly.FromDateTime(DateTime.Now);
        var to = from.AddDays(6);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();

        var q = _db.ShiftRegistrations.Include(r => r.Employee).Include(r => r.Store).AsNoTracking()
            .Where(r => r.WorkDate >= from && r.WorkDate <= to);
        if (ctx.UserCtx.Role == "Employee" && ctx.UserCtx.EmployeeId.HasValue)
            q = q.Where(r => r.EmployeeId == ctx.UserCtx.EmployeeId.Value);
        if (storeIds != null) q = q.Where(r => storeIds.Contains(r.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(r => r.StoreId == ctx.StoreId.Value);

        var count = await q.CountAsync();
        var pending = await q.CountAsync(r => r.Status == "Pending");
        return Ok($"Tuần này ({from:dd/MM}–{to:dd/MM}): {count} ca đăng ký, {pending} chờ duyệt.", "/dashboard/shift-registrations", count > 0);
    }

    private async Task<WfAssistantExecutionResult> ShiftApprovedTodayAsync(WfAssistantExecutionContext ctx)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();

        var q = _db.ShiftRegistrations.AsNoTracking()
            .Where(r => r.WorkDate == today && r.Status == "Approved");
        if (storeIds != null) q = q.Where(r => storeIds.Contains(r.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(r => r.StoreId == ctx.StoreId.Value);

        var count = await q.CountAsync();
        var storeLabel = ctx.StoreName != null ? $" tại {ctx.StoreName}" : "";
        return Ok($"Hôm nay{storeLabel} có {count} ca đã duyệt.", "/dashboard/shift-registrations", count > 0);
    }

    private async Task<WfAssistantExecutionResult> ShiftMyTodayAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Chưa liên kết nhân viên.", "/dashboard/profile");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var list = await _db.ShiftRegistrations.Include(r => r.Store).AsNoTracking()
            .Where(r => r.EmployeeId == eid.Value && r.WorkDate == today
                && (r.Status == "Pending" || r.Status == "Approved"))
            .OrderBy(r => r.StartTime).ToListAsync();

        if (list.Count == 0)
            return Ok("Hôm nay chưa có ca đăng ký/duyệt.", "/dashboard/shift-registrations");

        var lines = list.Select(r =>
            $"• {r.Store?.Name} — {r.StartTime:HH:mm}–{r.EndTime:HH:mm} — {r.Status}");
        return Ok("Ca hôm nay:\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> ShiftMyWeekAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Chưa liên kết nhân viên.", "/dashboard/profile");

        var from = DateOnly.FromDateTime(DateTime.Now);
        var to = from.AddDays(6);
        var list = await _db.ShiftRegistrations.Include(r => r.Store).AsNoTracking()
            .Where(r => r.EmployeeId == eid.Value && r.WorkDate >= from && r.WorkDate <= to
                && r.Status != "Cancelled")
            .OrderBy(r => r.WorkDate).ThenBy(r => r.StartTime).Take(15).ToListAsync();

        if (list.Count == 0)
            return Ok("Tuần này chưa có ca.", "/dashboard/shift-registrations");

        var lines = list.Select(r =>
            $"• {r.WorkDate:dd/MM} {r.Store?.Name} {r.StartTime:HH:mm}–{r.EndTime:HH:mm} ({r.Status})");
        return Ok("Lịch tuần này:\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> UnderstaffedAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Chỉ quản lý/admin xem thiếu nhân sự.", "/dashboard/shift-registrations");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();

        var understaffed = await OperationsDashboardService.GetUnderstaffedStoresAsync(_db, today, storeIds);
        if (ctx.StoreId.HasValue)
            understaffed = understaffed.Where(s => s.StoreId == ctx.StoreId.Value).ToList();

        if (understaffed.Count == 0)
            return Ok("Hôm nay không có CH nào thiếu nhân sự so với yêu cầu.", "/dashboard/shift-registrations");

        var lines = understaffed.Take(10).Select(s =>
            $"• {s.StoreName}: {s.ApprovedCount}/{s.RequiredCount} NV");
        return Ok("CH thiếu nhân sự hôm nay:\n" + string.Join("\n", lines), "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> ManagerStoresAsync(WfAssistantExecutionContext ctx)
    {
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();
        if (storeIds == null)
            return Ok("Admin xem được tất cả cửa hàng.", "/dashboard/stores", true);

        var stores = await _db.Stores.AsNoTracking()
            .Where(s => storeIds.Contains(s.Id)).OrderBy(s => s.Name).ToListAsync();
        if (stores.Count == 0)
            return Ok("Chưa được gán quản lý cửa hàng nào.", "/dashboard/stores");

        var lines = stores.Select(s => $"• {s.Name}");
        return Ok("Cửa hàng anh/chị quản lý:\n" + string.Join("\n", lines), "/dashboard/stores", true);
    }

    private static WfAssistantExecutionResult AutoScheduleHint(WfAssistantExecutionContext ctx) =>
        Ok("Vào **Phân ca** → chọn CH và tuần → bấm **Tự xếp lịch** để hệ thống gợi ý ca.", "/dashboard/shift-registrations", true);

    private async Task<WfAssistantExecutionResult> RegistrationHorizonAsync(WfAssistantExecutionContext ctx)
    {
        var store = ctx.StoreId.HasValue
            ? await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == ctx.StoreId.Value)
            : await _db.Stores.AsNoTracking().Where(s => s.IsActive).FirstOrDefaultAsync();
        var days = store?.RegistrationHorizonDays ?? 14;
        return Ok($"NV có thể đăng ký ca trước tối đa **{days} ngày** (theo cấu hình CH).", "/dashboard/shift-registrations", true);
    }

    private async Task<WfAssistantExecutionResult> PayrollMyHistoryAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Chưa liên kết nhân viên.", "/dashboard/profile");

        var details = await _db.PayrollDetails.Include(d => d.Payroll).ThenInclude(p => p!.Store).AsNoTracking()
            .Where(d => d.EmployeeId == eid.Value)
            .OrderByDescending(d => d.Payroll!.Year).ThenByDescending(d => d.Payroll!.Month)
            .Take(6).ToListAsync();

        if (details.Count == 0)
            return Ok("Chưa có bảng lương nào.", "/dashboard/payroll");

        var lines = details.Select(d =>
            $"• {d.Payroll!.Month:00}/{d.Payroll.Year} — {d.Payroll.Store?.Name} — {d.NetSalary:N0}đ");
        return Ok("Lương gần đây:\n" + string.Join("\n", lines), "/dashboard/payroll", true);
    }

    private async Task<WfAssistantExecutionResult> PayrollListByStoreAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("NV xem «lương của em».", "/dashboard/payroll");

        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();
        var q = _db.Payrolls.Include(p => p.Store).AsNoTracking().AsQueryable();
        if (storeIds != null) q = q.Where(p => storeIds.Contains(p.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(p => p.StoreId == ctx.StoreId.Value);

        var list = await q.OrderByDescending(p => p.Year).ThenByDescending(p => p.Month).Take(8).ToListAsync();
        if (list.Count == 0)
            return Ok("Chưa có bảng lương.", "/dashboard/payroll");

        var rows = list.Select(p => new WfAssistantRow
        {
            Title = $"{p.Store?.Name} — {p.Month:00}/{p.Year}",
            Subtitle = $"{p.Status} · {p.TotalAmount:N0}đ",
            Link = "/dashboard/payroll",
        }).ToList();
        return Ok($"Có {list.Count} bảng lương gần nhất:", "/dashboard/payroll", true, rows);
    }

    private async Task<WfAssistantExecutionResult> PayrollStatusAsync(WfAssistantExecutionContext ctx)
    {
        var now = DateTime.Now;
        var q = _db.Payrolls.AsNoTracking()
            .Where(p => p.Month == now.Month && p.Year == now.Year);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();
        if (storeIds != null) q = q.Where(p => storeIds.Contains(p.StoreId));

        var draft = await q.CountAsync(p => p.Status == "Draft");
        var approved = await q.CountAsync(p => p.Status == "Approved");
        return Ok($"Lương tháng {now.Month}/{now.Year}: {draft} bản nháp, {approved} đã duyệt.", "/dashboard/payroll", draft + approved > 0);
    }

    private async Task<WfAssistantExecutionResult> EmployeeListAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Chỉ quản lý/admin xem danh sách NV.", "/dashboard/employees");

        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();
        var q = _db.Employees.AsNoTracking().Where(e => e.IsActive);
        if (storeIds != null)
        {
            var empIds = await _db.EmployeeStores.AsNoTracking()
                .Where(es => storeIds.Contains(es.StoreId))
                .Select(es => es.EmployeeId).Distinct().ToListAsync();
            q = q.Where(e => empIds.Contains(e.Id) || (e.PrimaryStoreId.HasValue && storeIds.Contains(e.PrimaryStoreId.Value)));
        }

        var count = await q.CountAsync();
        return Ok($"Có {count} nhân viên đang hoạt động trong phạm vi của anh/chị.", "/dashboard/employees", count > 0);
    }

    private async Task<WfAssistantExecutionResult> OperationsKpiAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Dashboard vận hành dành cho quản lý/admin.", "/dashboard/home");

        var today = DateOnly.FromDateTime(DateTime.Now);
        var scope = new UserStoreScope(_db, ctx.UserCtx.User);
        var storeIds = await scope.GetManagedStoreIdsAsync();
        var dto = await OperationsDashboardService.BuildAsync(_db, today, storeIds, ctx.StoreId);

        var k = dto.Kpi;
        var missing = dto.MissingCheckIn.Count;
        var reply = $"Tóm tắt hôm nay ({today:dd/MM}):\n"
            + $"• Ca lên lịch: {k.TotalScheduled} · Đã check-in: {k.CheckedIn} · Trễ: {k.Late} · Chưa vào: {missing} · Nghỉ: {k.OnLeave}\n"
            + $"• Chi phí nhân sự hôm nay: {k.TodayLaborCost:N0}đ";
        return Ok(reply, "/dashboard/home", true);
    }

    private static WfAssistantExecutionResult ActionReviewAttendance(WfAssistantExecutionContext ctx) =>
        Ok("Mở **Chấm công** để xác nhận giờ cuối ngày.", "/dashboard/attendance", true);

    private async Task<WfAssistantExecutionResult> AnnouncementsUnreadAsync(WfAssistantExecutionContext ctx)
    {
        var visible = await AnnouncementVisibility.QueryAsync(_db, ctx.UserCtx.User, activeOnly: true);
        var count = await visible.CountAsync();
        return Ok(count > 0
            ? $"Có {count} thông báo đang hiển thị. Mở mục Thông báo để xem."
            : "Không có thông báo mới.",
            "/dashboard/announcements", count > 0);
    }

    private static WfAssistantExecutionResult GenericFallback(WfAssistantExecutionContext ctx) =>
        Ok(
            $"Skill «{ctx.Skill.Name}» đang được bổ sung. Anh/chị thử hỏi «bạn có thể làm gì» hoặc mở trang liên quan.",
            ctx.Skill.ActionUrl ?? "/dashboard/home",
            false);

    private static WfAssistantExecutionResult Ok(string reply, string? url = null, bool hasData = false, List<WfAssistantRow>? rows = null) =>
        new() { Reply = reply, ActionUrl = url, HasData = hasData, Rows = rows };
}
