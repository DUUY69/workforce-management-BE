using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Attendance;

namespace WorkforceManagement.Api.Services;

public sealed class WfAssistantAlertService
{
    private readonly AppDbContext _db;
    private static readonly Dictionary<string, DateTime> Dismissed = new();

    public WfAssistantAlertService(AppDbContext db) => _db = db;

    public async Task<List<WfAssistantAlertItem>> GetActiveAlertsAsync(ClaimsPrincipal user, string role)
    {
        if (role == "Employee") return [];

        var userId = ParseUserId(user);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var scope = new UserStoreScope(_db, user);
        var storeIds = await scope.GetManagedStoreIdsAsync();
        var alerts = new List<WfAssistantAlertItem>();

        var pendingQ = _db.ShiftRegistrations.AsNoTracking().Where(r => r.Status == "Pending");
        if (storeIds != null) pendingQ = pendingQ.Where(r => storeIds.Contains(r.StoreId));
        var pending = await pendingQ.CountAsync();
        if (pending > 0)
        {
            alerts.Add(new WfAssistantAlertItem
            {
                Key = "shift_pending",
                Title = $"{pending} ca chờ duyệt",
                Message = "Có đăng ký ca đang chờ quản lý duyệt.",
                Severity = pending >= 5 ? "warn" : "info",
                ActionUrl = "/dashboard/shift-registrations",
                SuggestedChat = "Ca chờ duyệt",
            });
        }

        var missingList = await OperationsDashboardService.GetMissingCheckInsAsync(_db, today, storeIds);
        var missing = missingList.Count;
        if (missing > 0)
        {
            alerts.Add(new WfAssistantAlertItem
            {
                Key = "missing_checkin",
                Title = $"{missing} NV chưa check-in",
                Message = "Có NV đã duyệt ca nhưng chưa vào ca hôm nay.",
                Severity = "warn",
                ActionUrl = "/dashboard/attendance",
                SuggestedChat = "Ai chưa check-in",
            });
        }

        var forgotList = await OperationsDashboardService.GetForgotCheckoutsAsync(_db, today, storeIds);
        var missingOut = forgotList.Count;
        if (missingOut > 0)
        {
            alerts.Add(new WfAssistantAlertItem
            {
                Key = "missing_checkout",
                Title = $"{missingOut} NV quên checkout",
                Message = "Có NV đã qua giờ ca nhưng chưa tan ca.",
                Severity = "info",
                ActionUrl = "/dashboard/attendance",
                SuggestedChat = "Ai quên checkout",
            });
        }

        var understaffedList = await OperationsDashboardService.GetUnderstaffedStoresAsync(_db, today, storeIds);
        var understaffed = understaffedList.Count;
        if (understaffed > 0)
        {
            alerts.Add(new WfAssistantAlertItem
            {
                Key = "shift_understaffed",
                Title = $"{understaffed} CH thiếu nhân sự",
                Message = "Có cửa hàng chưa đủ NV theo cấu hình hôm nay.",
                Severity = "warn",
                ActionUrl = "/dashboard/shift-registrations",
                SuggestedChat = "CH thiếu nhân sự",
            });
        }

        var qFlag = _db.Attendances.AsNoTracking().Where(a => a.WorkDate == today && a.FlaggedForReview);
        if (storeIds != null) qFlag = qFlag.Where(a => storeIds.Contains(a.StoreId));
        var flagged = await qFlag.CountAsync();
        if (flagged > 0)
        {
            alerts.Add(new WfAssistantAlertItem
            {
                Key = "attendance_flagged",
                Title = $"{flagged} bản ghi bị cờ",
                Message = "Có chấm công cần kiểm tra sửa giờ.",
                Severity = "warn",
                ActionUrl = "/dashboard/attendance",
                SuggestedChat = "Bản ghi bị cờ",
            });
        }

        var qRev = _db.Attendances.AsNoTracking()
            .Where(a => a.WorkDate == today && a.ReviewStatus == "PendingReview");
        if (storeIds != null) qRev = qRev.Where(a => storeIds.Contains(a.StoreId));
        var pendingRev = await qRev.CountAsync();
        if (pendingRev > 0)
        {
            alerts.Add(new WfAssistantAlertItem
            {
                Key = "attendance_pending_review",
                Title = $"{pendingRev} chờ xác nhận giờ",
                Message = "Có chấm công chờ QL xác nhận.",
                Severity = "info",
                ActionUrl = "/dashboard/attendance",
                SuggestedChat = "Chờ xác nhận chấm công",
            });
        }

        return alerts.Where(a => !IsDismissed(userId, a.Key)).ToList();
    }

    public void Dismiss(int userId, string key) =>
        Dismissed[$"{userId}:{key}"] = DateTime.UtcNow.AddHours(8);

    private static bool IsDismissed(int userId, string key)
    {
        var k = $"{userId}:{key}";
        return Dismissed.TryGetValue(k, out var until) && until > DateTime.UtcNow;
    }

    private static int ParseUserId(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
}
