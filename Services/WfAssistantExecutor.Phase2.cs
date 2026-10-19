using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Payroll;

namespace WorkforceManagement.Api.Services;

public sealed partial class WfAssistantExecutor
{
    private static bool WantsPayrollExecute(string message)
    {
        var q = WfAssistantText.Normalize(message);
        return WfAssistantText.ContainsAny(q, "tinh luong", "chay bang luong", "tao bang luong", "generate payroll");
    }

    private static bool WantsBatchApprove(string message)
    {
        var q = WfAssistantText.Normalize(message);
        return WfAssistantText.ContainsAny(q, "duyet tat ca", "duyet het", "duyet hang loat", "approve all");
    }

    // ── Destructive action previews ───────────────────────────────────────────

    private async Task<string> ApproveShiftsPreviewAsync(WfAssistantExecutionContext ctx)
    {
        var (pending, multiHour, storeLabel) = await CountApprovableShiftsAsync(ctx);
        if (pending == 0)
            return "Không có ca 1 giờ chờ duyệt (ca dài cần duyệt từng khung trên lưới).";
        return $"Có **{pending}** ca 1 giờ chờ duyệt{storeLabel}"
            + (multiHour > 0 ? $" (+{multiHour} ca dài bỏ qua)" : "")
            + ".\nAnh/chị xác nhận để em duyệt hàng loạt?";
    }

    private async Task<string> RunPayrollPreviewAsync(WfAssistantExecutionContext ctx)
    {
        if (!ctx.StoreId.HasValue)
            return "Nói rõ CH (vd: «tính lương Q7 tháng này») rồi xác nhận.";
        var now = DateTime.Now;
        var name = ctx.StoreName ?? (await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == ctx.StoreId))?.Name ?? "CH";
        return $"Em sẽ **tính lương** {name} tháng **{now.Month}/{now.Year}** (ghi đè bản nháp nếu có).\nXác nhận?";
    }

    // ── Real actions ──────────────────────────────────────────────────────────

    private async Task<WfAssistantExecutionResult> ActionApproveShiftsAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Chỉ QL/admin duyệt ca.", "/dashboard/shift-registrations");

        if (!WantsBatchApprove(ctx.Message) && ctx.UserCtx.ConfirmExecute != true)
            return Ok("Mở **Phân ca** để duyệt từng ca, hoặc hỏi «duyệt hết ca chờ».", "/dashboard/shift-registrations", true);

        if (ctx.UserCtx.ConfirmExecute != true)
            return Ok(await ApproveShiftsPreviewAsync(ctx), "/dashboard/shift-registrations", true);

        var scope = await ScopeAsync(ctx);
        var storeIds = await scope.GetManagedStoreIdsAsync();
        var q = _db.ShiftRegistrations.Where(r => r.Status == "Pending");
        if (storeIds != null) q = q.Where(r => storeIds.Contains(r.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(r => r.StoreId == ctx.StoreId.Value);

        var pending = await q.OrderBy(r => r.WorkDate).Take(80).ToListAsync();
        var approved = 0;
        var skipped = 0;
        var failed = 0;
        var userId = ctx.UserCtx.UserId;

        foreach (var reg in pending)
        {
            if (ShiftRegistrationSliceService.IsMultiHour(reg.StartTime, reg.EndTime))
            {
                skipped++;
                continue;
            }
            var (ok, _) = await ShiftScheduleService.CanApproveAsync(_db, reg);
            if (!ok)
            {
                failed++;
                continue;
            }
            reg.Status = "Approved";
            reg.ReviewedBy = userId;
            reg.ReviewedAt = DateTime.UtcNow;
            approved++;
        }

        if (approved > 0) await _db.SaveChangesAsync();

        var parts = new List<string> { $"Đã duyệt **{approved}** ca" };
        if (skipped > 0) parts.Add($"{skipped} ca dài bỏ qua");
        if (failed > 0) parts.Add($"{failed} ca trùng giờ/lỗi");
        return Ok(string.Join(" · ", parts) + ".", "/dashboard/shift-registrations", approved > 0);
    }

    private async Task<WfAssistantExecutionResult> ActionRunPayrollAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Chỉ QL/admin tính lương.", "/dashboard/payroll");

        var now = DateTime.Now;
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var statusQ = _db.Payrolls.AsNoTracking()
            .Where(p => p.Month == now.Month && p.Year == now.Year);
        if (storeIds != null) statusQ = statusQ.Where(p => storeIds.Contains(p.StoreId));
        if (ctx.StoreId.HasValue) statusQ = statusQ.Where(p => p.StoreId == ctx.StoreId.Value);
        var draft = await statusQ.CountAsync(p => p.Status == "Draft");
        var approved = await statusQ.CountAsync(p => p.Status == "Approved");
        var storeLabel = ctx.StoreName != null ? $" {ctx.StoreName}" : "";

        if (!WantsPayrollExecute(ctx.Message) && ctx.UserCtx.ConfirmExecute != true)
        {
            return Ok(
                $"Lương {now.Month}/{now.Year}{storeLabel}: {draft} bản nháp, {approved} đã duyệt.\n"
                + "Hỏi «tính lương [CH] tháng này» để em chạy tính.",
                "/dashboard/payroll", true);
        }

        if (ctx.UserCtx.ConfirmExecute != true)
            return Ok(await RunPayrollPreviewAsync(ctx), "/dashboard/payroll", true);

        if (!ctx.StoreId.HasValue)
            return Ok("Nói rõ CH (vd: «tính lương Q7 tháng này»).", "/dashboard/payroll");

        if (storeIds != null && !storeIds.Contains(ctx.StoreId.Value))
            return Ok("Anh/chị không có quyền tính lương CH này.", "/dashboard/payroll");

        try
        {
            var dto = await _payroll.GenerateAsync(new GeneratePayrollDto
            {
                StoreId = ctx.StoreId.Value,
                Month = now.Month,
                Year = now.Year,
            }, ctx.UserCtx.UserId);
            return Ok(
                $"Đã tính lương **{ctx.StoreName ?? dto.StoreName}** tháng {now.Month}/{now.Year} — {dto.Details?.Count ?? 0} NV, tổng {dto.TotalAmount:N0}đ.",
                $"/dashboard/payroll/{dto.Id}", true);
        }
        catch (Exception ex)
        {
            return Ok($"Không tính được lương: {ex.Message}", "/dashboard/payroll");
        }
    }

    private async Task<(int pending, int multiHour, string storeLabel)> CountApprovableShiftsAsync(WfAssistantExecutionContext ctx)
    {
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.ShiftRegistrations.AsNoTracking().Where(r => r.Status == "Pending");
        if (storeIds != null) q = q.Where(r => storeIds.Contains(r.StoreId));
        if (ctx.StoreId.HasValue) q = q.Where(r => r.StoreId == ctx.StoreId.Value);
        var list = await q.ToListAsync();
        var multi = list.Count(r => ShiftRegistrationSliceService.IsMultiHour(r.StartTime, r.EndTime));
        var single = list.Count - multi;
        var label = ctx.StoreName != null ? $" tại **{ctx.StoreName}**" : "";
        return (single, multi, label);
    }

    // ── Camera AI ─────────────────────────────────────────────────────────────

    private async Task<WfAssistantExecutionResult> CameraStoresActiveAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("Camera AI dành cho admin.", "/dashboard/cameras");
        var q = _db.Stores.AsNoTracking().Where(s => s.IsActive && s.CheckinCameraEnabled);
        if (ctx.StoreId.HasValue) q = q.Where(s => s.Id == ctx.StoreId.Value);
        var list = await q.OrderBy(s => s.Name).Take(12).ToListAsync();
        if (list.Count == 0) return Ok("Không có CH nào bật camera check-in.", "/dashboard/cameras");
        var lines = list.Select(s =>
        {
            var src = string.IsNullOrWhiteSpace(s.CheckinCameraRtsp) ? "webcam" : "RTSP";
            return $"• {s.Name} ({src})";
        });
        return Ok($"**{list.Count}** CH bật camera AI:\n" + string.Join("\n", lines), "/dashboard/cameras", true);
    }

    private async Task<WfAssistantExecutionResult> CameraRecognitionTodayAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee") return Ok("QL xem nhận diện camera.", "/dashboard/cameras");
        var from = DateTime.Today;
        var to = from.AddDays(1);
        var q = _db.FaceRecognitionLogs.AsNoTracking()
            .Where(l => l.RecognizedAt >= from && l.RecognizedAt < to);
        if (ctx.StoreId.HasValue) q = q.Where(l => l.StoreId == ctx.StoreId.Value);
        var total = await q.CountAsync();
        if (total == 0) return Ok("Hôm nay chưa có log nhận diện khuôn mặt.", "/dashboard/cameras");
        var top = await q.GroupBy(l => l.EmployeeId)
            .Select(g => new { EmployeeId = g.Key, Cnt = g.Count() })
            .OrderByDescending(x => x.Cnt)
            .Take(6)
            .ToListAsync();
        var empIds = top.Select(t => t.EmployeeId).ToList();
        var names = await _db.Employees.AsNoTracking()
            .Where(e => empIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.FullName);
        var lines = top.Select(t => $"• {names.GetValueOrDefault(t.EmployeeId, "?")}: {t.Cnt} lần");
        var storeLabel = ctx.StoreName != null ? $" {ctx.StoreName}" : "";
        return Ok($"Nhận diện hôm nay{storeLabel}: **{total}** lần\n" + string.Join("\n", lines), "/dashboard/cameras", true);
    }

    private async Task<WfAssistantExecutionResult> CameraRecognitionHistoryAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee" && !ctx.UserCtx.EmployeeId.HasValue)
            return Ok("Tài khoản chưa liên kết NV.", "/dashboard/profile");
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV (vd: «lịch sử nhận diện Oanh»).", "/dashboard/cameras");
        var q = _db.FaceRecognitionLogs.Include(l => l.Store).AsNoTracking()
            .Where(l => l.EmployeeId == eid.Value);
        var list = await q.OrderByDescending(l => l.RecognizedAt).Take(8).ToListAsync();
        if (list.Count == 0)
            return Ok($"{ctx.EmployeeName ?? "NV"} chưa có log nhận diện.", "/dashboard/cameras");
        var lines = list.Select(l =>
            $"• {l.RecognizedAt:dd/MM HH:mm} — {l.Store?.Name ?? "CH"} — {l.Confidence:0.#}%");
        return Ok($"Lịch sử nhận diện ({list.Count} gần nhất):\n" + string.Join("\n", lines), "/dashboard/cameras", true);
    }

    // ── Employee extended ─────────────────────────────────────────────────────

    private async Task<WfAssistantExecutionResult> EmployeeFaceStatusAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/employees");
        var e = await _db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.Id == eid.Value);
        if (e == null) return Ok("Không tìm thấy NV.", "/dashboard/employees");
        var status = e.FaceRegistered ? "Đã đăng ký" : "Chưa đăng ký";
        var when = e.FaceUpdatedAt.HasValue ? $" (cập nhật {e.FaceUpdatedAt.Value.ToLocalTime():dd/MM/yyyy})" : "";
        return Ok($"**{e.FullName}**: {status}{when}", "/dashboard/employees", true);
    }

    private async Task<WfAssistantExecutionResult> EmployeeFaceNotRegisteredAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role == "Employee")
            return Ok("QL/admin xem NV chưa đăng ký mặt.", "/dashboard/employees");
        var storeIds = await (await ScopeAsync(ctx)).GetManagedStoreIdsAsync();
        var q = _db.Employees.AsNoTracking().Where(e => e.IsActive && !e.FaceRegistered);
        if (storeIds != null) q = q.Where(e => e.PrimaryStoreId != null && storeIds.Contains(e.PrimaryStoreId.Value));
        if (ctx.StoreId.HasValue) q = q.Where(e => e.PrimaryStoreId == ctx.StoreId.Value);
        var list = await q.OrderBy(e => e.FullName).Take(12).ToListAsync();
        if (list.Count == 0) return Ok("Tất cả NV đang hoạt động đã đăng ký khuôn mặt.", "/dashboard/employees");
        var lines = list.Select(e => $"• {e.FullName} ({e.EmployeeCode})");
        return Ok($"**{list.Count}** NV chưa đăng ký mặt:\n" + string.Join("\n", lines), "/dashboard/employees", true);
    }

    private async Task<WfAssistantExecutionResult> EmployeeWorkExperienceAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/employees");
        var list = await _db.EmployeeWorkExperiences.AsNoTracking()
            .Where(x => x.EmployeeId == eid.Value)
            .OrderByDescending(x => x.StartDate)
            .Take(6)
            .ToListAsync();
        if (list.Count == 0)
            return Ok($"{ctx.EmployeeName ?? "NV"} chưa có kinh nghiệm làm việc.", "/dashboard/employees");
        var lines = list.Select(x =>
        {
            var end = x.EndDate.HasValue ? x.EndDate.Value.ToString("yyyy") : "nay";
            return $"• {x.CompanyName} — {x.Position} ({x.StartDate:yyyy}–{end})";
        });
        return Ok($"Kinh nghiệm {ctx.EmployeeName ?? "NV"}:\n" + string.Join("\n", lines), "/dashboard/employees", true);
    }

    private async Task<WfAssistantExecutionResult> EmployeeSalaryCoefficientHistoryAsync(WfAssistantExecutionContext ctx)
    {
        var eid = ctx.EmployeeId ?? ctx.UserCtx.EmployeeId;
        if (!eid.HasValue) return Ok("Nói rõ NV.", "/dashboard/employees");
        var list = await _db.SalaryCoefficients.AsNoTracking()
            .Where(sc => sc.EmployeeId == eid.Value)
            .OrderByDescending(sc => sc.EffectiveFrom)
            .Take(6)
            .ToListAsync();
        if (list.Count == 0)
            return Ok($"{ctx.EmployeeName ?? "NV"} chưa có lịch sử hệ số lương.", "/dashboard/employees");
        var lines = list.Select(sc =>
            $"• {sc.EffectiveFrom:dd/MM/yyyy}: {sc.BaseSalaryPerHour:N0}đ/giờ ×{sc.Coefficient} ({sc.SalaryType})");
        return Ok($"Lịch sử hệ số {ctx.EmployeeName ?? "NV"}:\n" + string.Join("\n", lines), "/dashboard/employees", true);
    }

    // ── Config extended ───────────────────────────────────────────────────────

    private async Task<WfAssistantExecutionResult> ConfigInsuranceRatesAsync(WfAssistantExecutionContext ctx)
    {
        if (ctx.UserCtx.Role != "Admin")
            return Ok("Mức BH hệ thống chỉ admin xem.", "/dashboard/admin-config");
        var list = await _db.InsuranceRates.AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.Code)
            .Take(10)
            .ToListAsync();
        if (list.Count == 0) return Ok("Chưa cấu hình mức bảo hiểm.", "/dashboard/admin-config");
        var lines = list.Select(r => $"• {r.Code}: {r.Amount:N0}đ/tháng — {r.Label ?? r.Code}");
        return Ok($"**{list.Count}** mức BH đang dùng:\n" + string.Join("\n", lines), "/dashboard/admin-config", true);
    }
}
