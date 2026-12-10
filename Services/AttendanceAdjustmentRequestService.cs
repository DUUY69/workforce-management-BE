using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Attendance;

namespace WorkforceManagement.Api.Services;

public class AttendanceAdjustmentException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public class AttendanceAdjustmentRequestService(AppDbContext db)
{
    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    private static void Fail(int code, string message) => throw new AttendanceAdjustmentException(code, message);

    private static int Actor(ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

    private static bool IsAdmin(ClaimsPrincipal user) => user.IsInRole("Admin");

    private static bool IsManager(ClaimsPrincipal user) => user.IsInRole("Manager");

    private IQueryable<AttendanceAdjustmentRequest> Visible(ClaimsPrincipal user, List<int>? managedStoreIds) =>
        db.AttendanceAdjustmentRequests.Where(r =>
            IsAdmin(user) || (managedStoreIds != null && managedStoreIds.Contains(r.StoreId)));

    private IQueryable<AttendanceAdjustmentRequest> WithIncludes(IQueryable<AttendanceAdjustmentRequest> query) =>
        query
            .Include(r => r.Employee)
            .Include(r => r.Store)
            .Include(r => r.RequestedBy).ThenInclude(u => u.Employee)
            .Include(r => r.ReviewedBy).ThenInclude(u => u!.Employee);

    public Task<bool> HasOverlappingWorkedAttendanceAsync(
        int employeeId,
        int storeId,
        DateOnly workDate,
        TimeOnly checkIn,
        TimeOnly checkOut,
        int? excludeAttendanceId)
    {
        return db.Attendances.AsNoTracking().AnyAsync(a =>
            a.EmployeeId == employeeId
            && a.StoreId == storeId
            && a.WorkDate == workDate
            && a.Status == "Worked"
            && a.CheckOut != null
            && (!excludeAttendanceId.HasValue || a.Id != excludeAttendanceId.Value)
            && a.CheckIn < checkOut
            && a.CheckOut.Value > checkIn);
    }

    public async Task<object> ListAsync(
        ClaimsPrincipal user,
        string? status,
        int? storeId,
        string? workDate,
        int? employeeId,
        int page,
        int pageSize)
    {
        if (!IsAdmin(user) && !IsManager(user))
            Fail(403, "Không có quyền xem giải trình chấm công.");

        if (!string.IsNullOrEmpty(status) && status is not ("Pending" or "Approved" or "Rejected"))
            Fail(400, "Trạng thái không hợp lệ.");

        var scope = new UserStoreScope(db, user);
        var managedIds = await scope.GetManagedStoreIdsAsync();
        if (storeId.HasValue && !(await scope.IsStoreFilterAllowedAsync(storeId)))
            Fail(403, "Không có quyền xem cửa hàng này.");

        var baseQuery = Visible(user, managedIds).AsNoTracking();
        if (storeId.HasValue)
            baseQuery = baseQuery.Where(r => r.StoreId == storeId.Value);
        if (!string.IsNullOrWhiteSpace(workDate))
        {
            if (!DateOnly.TryParse(workDate, out var wd))
                Fail(400, "workDate không hợp lệ.");
            baseQuery = baseQuery.Where(r => r.WorkDate == wd);
        }
        if (employeeId.HasValue)
            baseQuery = baseQuery.Where(r => r.EmployeeId == employeeId.Value);

        int pendingCount = await baseQuery.CountAsync(r => r.Status == "Pending");

        var filtered = string.IsNullOrEmpty(status)
            ? baseQuery
            : baseQuery.Where(r => r.Status == status);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        int total = await filtered.CountAsync();
        var rows = await WithIncludes(filtered)
            .OrderByDescending(r => r.Status == "Pending")
            .ThenByDescending(r => r.RequestedAt)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new
        {
            items = rows.Select(Map).ToList(),
            total,
            pendingCount,
            page,
            pageSize
        };
    }

    public async Task<AttendanceAdjustmentRequestDto> GetAsync(ClaimsPrincipal user, int id)
    {
        if (!IsAdmin(user) && !IsManager(user))
            Fail(403, "Không có quyền xem giải trình chấm công.");

        var managedIds = await new UserStoreScope(db, user).GetManagedStoreIdsAsync();
        var row = await WithIncludes(Visible(user, managedIds).AsNoTracking())
            .SingleOrDefaultAsync(r => r.Id == id);
        if (row == null)
            Fail(404, "Không tìm thấy giải trình chấm công.");

        return Map(row);
    }

    public async Task<AttendanceAdjustmentRequestDto> CreateAsync(ClaimsPrincipal user, CreateAttendanceAdjustmentRequestDto dto)
    {
        if (!IsManager(user) || IsAdmin(user))
            Fail(403, IsAdmin(user)
                ? "Admin có thể thao tác chấm công trực tiếp."
                : "Chỉ quản lý được gửi giải trình chấm công.");

        string requestType = (dto.RequestType ?? "").Trim();
        if (requestType is not ("ManualRecord" or "EditTime"))
            Fail(400, "Loại giải trình không hợp lệ (ManualRecord hoặc EditTime).");

        string reason = (dto.Reason ?? "").Trim();
        if (reason.Length is < 1 or > 2000)
            Fail(400, "Vui lòng nhập lý do giải trình (tối đa 2000 ký tự).");

        if (!TimeOnly.TryParse(dto.ProposedCheckIn, out var proposedInRaw))
            Fail(400, "Giờ vào đề xuất không hợp lệ (HH:mm).");
        if (!TimeOnly.TryParse(dto.ProposedCheckOut, out var proposedOutRaw))
            Fail(400, "Giờ ra đề xuất không hợp lệ (HH:mm).");

        TimeOnly proposedIn = AttendanceRules.TruncateToMinute(proposedInRaw);
        TimeOnly proposedOut = AttendanceRules.TruncateToMinute(proposedOutRaw);
        if (proposedOut <= proposedIn)
            Fail(400, "Giờ ra phải sau giờ vào.");

        var scope = new UserStoreScope(db, user);
        int actorId = Actor(user);
        AttendanceAdjustmentRequest entity;

        if (requestType == "ManualRecord")
        {
            if (!dto.ShiftRegistrationId.HasValue || dto.ShiftRegistrationId.Value <= 0)
                Fail(400, "Thiếu thông tin ca đăng ký để giải trình chấm hộ.");

            var reg = await db.ShiftRegistrations
                .Include(r => r.Employee)
                .Include(r => r.Store)
                .FirstOrDefaultAsync(r => r.Id == dto.ShiftRegistrationId.Value);
            if (reg == null)
                Fail(404, "Không tìm thấy ca đăng ký.");
            if (reg.Status != "Approved")
                Fail(400, "Chỉ giải trình chấm hộ cho ca đã duyệt.");
            if (!(await scope.CanAccessStoreAsync(reg.StoreId)))
                Fail(403, "Không có quyền thao tác cửa hàng này.");
            if (reg.WorkDate > PayrollRules.GetVietnamToday())
                Fail(400, "Không thể chấm công cho ngày tương lai.");

            var shifts = await db.ShiftRegistrations.AsNoTracking()
                .Where(r => r.EmployeeId == reg.EmployeeId
                    && r.StoreId == reg.StoreId
                    && r.WorkDate == reg.WorkDate
                    && r.Status == "Approved")
                .OrderBy(r => r.StartTime)
                .ToListAsync();
            var blocks = ShiftBlockMerge.MergeAdjacent(shifts);
            var block = ShiftBlockMerge.FindBlockContaining(blocks, reg.Id);
            if (block == null)
                Fail(400, "Không tìm thấy khối ca đã duyệt.");

            if (await AttendanceLookup.HasAttendanceForBlockAsync(db, reg.EmployeeId, reg.WorkDate, block))
                Fail(409, "Đã có bản ghi chấm công cho khối ca này. Vui lòng gửi giải trình sửa giờ.");

            bool duplicatePending = await db.AttendanceAdjustmentRequests.AsNoTracking().AnyAsync(r =>
                r.Status == "Pending"
                && r.RequestType == "ManualRecord"
                && r.EmployeeId == reg.EmployeeId
                && r.StoreId == reg.StoreId
                && r.WorkDate == reg.WorkDate
                && r.ShiftRegistrationId.HasValue
                && block.RegistrationIds.Contains(r.ShiftRegistrationId.Value));
            if (duplicatePending)
                Fail(409, "Khối ca này đang có giải trình chấm hộ chờ Admin duyệt.");

            if (await HasOverlappingWorkedAttendanceAsync(reg.EmployeeId, reg.StoreId, reg.WorkDate, proposedIn, proposedOut, null))
                Fail(409, "Khung giờ đề xuất bị trùng với ca đã chấm công khác trong ngày.");

            entity = new AttendanceAdjustmentRequest
            {
                RequestType = "ManualRecord",
                EmployeeId = reg.EmployeeId,
                StoreId = reg.StoreId,
                WorkDate = reg.WorkDate,
                ShiftRegistrationId = block.FirstRegistrationId,
                AttendanceId = null,
                ScheduledStart = block.StartTime,
                ScheduledEnd = block.EndTime,
                OriginalReviewStatus = "None",
                ProposedCheckIn = proposedIn,
                ProposedCheckOut = proposedOut,
                Reason = reason,
                Status = "Pending",
                RequestedByUserId = actorId,
                RequestedAt = DateTime.UtcNow,
            };
        }
        else
        {
            if (!dto.AttendanceId.HasValue || dto.AttendanceId.Value <= 0)
                Fail(400, "Thiếu ID bản ghi chấm công cần giải trình sửa giờ.");

            var att = await db.Attendances
                .Include(a => a.Employee)
                .Include(a => a.Store)
                .FirstOrDefaultAsync(a => a.Id == dto.AttendanceId.Value);
            if (att == null)
                Fail(404, "Không tìm thấy bản ghi chấm công.");
            if (att.Status == "Absent")
                Fail(400, "Bản ghi đã đánh dấu vắng không thể giải trình sửa giờ.");
            if (!(await scope.CanAccessStoreAsync(att.StoreId)))
                Fail(403, "Không có quyền thao tác cửa hàng này.");

            bool duplicatePending = await db.AttendanceAdjustmentRequests.AsNoTracking().AnyAsync(r =>
                r.Status == "Pending" && r.AttendanceId == att.Id);
            if (duplicatePending)
                Fail(409, "Bản ghi này đang có giải trình chờ Admin duyệt.");

            if (await HasOverlappingWorkedAttendanceAsync(att.EmployeeId, att.StoreId, att.WorkDate, proposedIn, proposedOut, att.Id))
                Fail(409, "Khung giờ đề xuất bị trùng với ca đã chấm công khác trong ngày.");

            var (schedStart, schedEnd) = await GetShiftTimesOrNullAsync(att);
            TimeOnly? origIn = null;
            TimeOnly? origOut = null;
            if (att.ReviewStatus == "Confirmed")
            {
                origIn = att.CheckIn;
                origOut = att.CheckOut;
            }
            else if (att.ActualCheckIn.HasValue && att.ActualCheckOut.HasValue && schedStart.HasValue && schedEnd.HasValue)
            {
                var resolved = AttendanceRules.ResolveFinalTimes(schedStart.Value, schedEnd.Value, att.ActualCheckIn.Value, att.ActualCheckOut.Value);
                origIn = resolved.CheckIn;
                origOut = resolved.CheckOut;
            }
            else
            {
                origIn = att.ActualCheckIn ?? att.CheckIn;
                origOut = att.ActualCheckOut ?? att.CheckOut;
            }

            entity = new AttendanceAdjustmentRequest
            {
                RequestType = "EditTime",
                EmployeeId = att.EmployeeId,
                StoreId = att.StoreId,
                WorkDate = att.WorkDate,
                ShiftRegistrationId = att.ShiftRegistrationId,
                AttendanceId = att.Id,
                ScheduledStart = schedStart,
                ScheduledEnd = schedEnd,
                ActualCheckIn = att.ActualCheckIn,
                ActualCheckOut = att.ActualCheckOut,
                OriginalCheckIn = origIn,
                OriginalCheckOut = origOut,
                OriginalReviewStatus = att.ReviewStatus,
                ProposedCheckIn = proposedIn,
                ProposedCheckOut = proposedOut,
                Reason = reason,
                Status = "Pending",
                RequestedByUserId = actorId,
                RequestedAt = DateTime.UtcNow,
            };
        }

        db.AttendanceAdjustmentRequests.Add(entity);
        await db.SaveChangesAsync();
        return await GetAsync(user, entity.Id);
    }

    public async Task<AttendanceAdjustmentRequestDto> ApproveAsync(
        ClaimsPrincipal user,
        int id,
        ApproveAttendanceAdjustmentRequestDto? dto)
    {
        if (!IsAdmin(user))
            Fail(403, "Chỉ Admin được duyệt giải trình chấm công.");

        int adminId = Actor(user);
        string? reviewNote = string.IsNullOrWhiteSpace(dto?.ReviewNote) ? null : dto!.ReviewNote!.Trim();

        await using var tx = await db.Database.BeginTransactionAsync();
        var req = await db.AttendanceAdjustmentRequests.SingleOrDefaultAsync(r => r.Id == id);
        if (req == null)
            Fail(404, "Không tìm thấy giải trình chấm công.");
        if (req.Status != "Pending")
            Fail(409, "Giải trình đã được xử lý. Vui lòng tải lại.");

        TimeOnly finalIn = req.ProposedCheckIn;
        TimeOnly finalOut = req.ProposedCheckOut;
        if (!string.IsNullOrWhiteSpace(dto?.CheckIn))
        {
            if (!TimeOnly.TryParse(dto.CheckIn, out var parsedIn))
                Fail(400, "Giờ vào không hợp lệ (HH:mm).");
            finalIn = AttendanceRules.TruncateToMinute(parsedIn);
        }
        if (!string.IsNullOrWhiteSpace(dto?.CheckOut))
        {
            if (!TimeOnly.TryParse(dto.CheckOut, out var parsedOut))
                Fail(400, "Giờ ra không hợp lệ (HH:mm).");
            finalOut = AttendanceRules.TruncateToMinute(parsedOut);
        }
        if (finalOut <= finalIn)
            Fail(400, "Giờ ra phải sau giờ vào.");

        if (req.RequestType == "ManualRecord")
        {
            if (req.ShiftRegistrationId.HasValue)
            {
                var reg = await db.ShiftRegistrations.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.Id == req.ShiftRegistrationId.Value);
                if (reg != null && await AttendanceLookup.HasAttendanceForRegistrationAsync(db, reg))
                    Fail(409, "Đã có bản ghi chấm công cho khối ca này.");
            }

            if (await HasOverlappingWorkedAttendanceAsync(req.EmployeeId, req.StoreId, req.WorkDate, finalIn, finalOut, null))
                Fail(409, "Khung giờ duyệt bị trùng với ca đã chấm công khác trong ngày.");

            decimal standardHours = await AttendanceRules.GetStandardHoursAsync(
                db, req.EmployeeId, req.StoreId, req.WorkDate, req.ShiftRegistrationId);

            var att = new Attendance
            {
                EmployeeId = req.EmployeeId,
                StoreId = req.StoreId,
                WorkDate = req.WorkDate,
                ShiftRegistrationId = req.ShiftRegistrationId,
                ActualCheckIn = finalIn,
                ActualCheckOut = finalOut,
                ReviewStatus = "Confirmed",
                FlaggedForReview = false,
                Note = BuildAttendanceNote(null, req, reviewNote, isManual: true),
                CreatedBy = adminId,
                UpdatedBy = adminId,
                UpdatedAt = DateTime.UtcNow,
            };
            AttendanceRules.ApplyWorkedTimes(att, finalIn, finalOut, standardHours);

            db.Attendances.Add(att);
            await db.SaveChangesAsync();
            req.AppliedAttendanceId = att.Id;
        }
        else
        {
            if (!req.AttendanceId.HasValue)
                Fail(409, "Giải trình thiếu liên kết bản ghi chấm công.");

            var att = await db.Attendances.FirstOrDefaultAsync(a => a.Id == req.AttendanceId.Value);
            if (att == null || att.Status == "Absent")
                Fail(409, "Bản ghi chấm công không còn tồn tại hoặc đã đánh dấu vắng.");

            if (await HasOverlappingWorkedAttendanceAsync(att.EmployeeId, att.StoreId, att.WorkDate, finalIn, finalOut, att.Id))
                Fail(409, "Khung giờ duyệt bị trùng với ca đã chấm công khác trong ngày.");

            decimal standardHours = await AttendanceRules.GetStandardHoursAsync(
                db, att.EmployeeId, att.StoreId, att.WorkDate, att.ShiftRegistrationId);

            att.ActualCheckIn ??= finalIn;
            att.ActualCheckOut ??= finalOut;
            AttendanceRules.ApplyWorkedTimes(att, finalIn, finalOut, standardHours);
            att.ReviewStatus = "Confirmed";
            att.EditCount++;
            att.FlaggedForReview = false;
            att.Note = BuildAttendanceNote(att.Note, req, reviewNote, isManual: false);
            att.UpdatedBy = adminId;
            att.UpdatedAt = DateTime.UtcNow;

            req.AppliedAttendanceId = att.Id;
        }

        req.Status = "Approved";
        req.ApprovedCheckIn = finalIn;
        req.ApprovedCheckOut = finalOut;
        req.ReviewedByUserId = adminId;
        req.ReviewedAt = DateTime.UtcNow;
        req.ReviewNote = reviewNote;

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return await GetAsync(user, id);
    }

    public async Task<AttendanceAdjustmentRequestDto> RejectAsync(
        ClaimsPrincipal user,
        int id,
        RejectAttendanceAdjustmentRequestDto dto)
    {
        if (!IsAdmin(user))
            Fail(403, "Chỉ Admin được từ chối giải trình chấm công.");

        string reviewNote = (dto.ReviewNote ?? "").Trim();
        if (reviewNote.Length is < 1 or > 2000)
            Fail(400, "Cần nhập lý do từ chối (tối đa 2000 ký tự).");

        var req = await db.AttendanceAdjustmentRequests.SingleOrDefaultAsync(r => r.Id == id);
        if (req == null)
            Fail(404, "Không tìm thấy giải trình chấm công.");
        if (req.Status != "Pending")
            Fail(409, "Giải trình đã được xử lý. Vui lòng tải lại.");

        req.Status = "Rejected";
        req.ReviewedByUserId = Actor(user);
        req.ReviewedAt = DateTime.UtcNow;
        req.ReviewNote = reviewNote;

        await db.SaveChangesAsync();
        return await GetAsync(user, id);
    }

    private async Task<(TimeOnly? Start, TimeOnly? End)> GetShiftTimesOrNullAsync(Attendance a)
    {
        var shifts = await db.ShiftRegistrations.AsNoTracking()
            .Where(r => r.EmployeeId == a.EmployeeId
                && r.StoreId == a.StoreId
                && r.WorkDate == a.WorkDate
                && r.Status == "Approved")
            .OrderBy(r => r.StartTime)
            .ToListAsync();
        if (shifts.Count == 0)
            return (null, null);

        var blocks = ShiftBlockMerge.MergeAdjacent(shifts);
        var block = ShiftBlockMerge.FindBlockForAttendance(blocks, a);
        return block != null ? (block.StartTime, block.EndTime) : (null, null);
    }

    private static string BuildAttendanceNote(string? existingNote, AttendanceAdjustmentRequest req, string? adminNote, bool isManual)
    {
        string prefix = isManual
            ? $"Admin duyệt chấm hộ (#{req.Id}): {req.Reason}"
            : $"Admin duyệt sửa giờ (#{req.Id}): {req.Reason}";
        if (!string.IsNullOrWhiteSpace(adminNote))
            prefix = $"{prefix} (Admin: {adminNote})";

        string combined = string.IsNullOrWhiteSpace(existingNote)
            ? prefix
            : $"{existingNote} | {prefix}";

        return combined.Length <= 500 ? combined : combined[..500];
    }

    private static AttendanceAdjustmentRequestDto Map(AttendanceAdjustmentRequest r)
    {
        decimal? approvedHours = (r.ApprovedCheckIn.HasValue && r.ApprovedCheckOut.HasValue)
            ? AttendanceRules.CalcWorkedHours(r.ApprovedCheckIn.Value, r.ApprovedCheckOut.Value)
            : null;

        return new AttendanceAdjustmentRequestDto
        {
            Id = r.Id,
            RequestType = r.RequestType,
            EmployeeId = r.EmployeeId,
            EmployeeCode = r.Employee?.EmployeeCode ?? "",
            EmployeeName = r.Employee?.FullName ?? "",
            StoreId = r.StoreId,
            StoreName = r.Store?.Name ?? "",
            WorkDate = r.WorkDate.ToString("yyyy-MM-dd"),
            ShiftRegistrationId = r.ShiftRegistrationId,
            AttendanceId = r.AttendanceId,
            AppliedAttendanceId = r.AppliedAttendanceId,
            ScheduledStart = r.ScheduledStart?.ToString("HH:mm"),
            ScheduledEnd = r.ScheduledEnd?.ToString("HH:mm"),
            ActualCheckIn = r.ActualCheckIn?.ToString("HH:mm"),
            ActualCheckOut = r.ActualCheckOut?.ToString("HH:mm"),
            OriginalCheckIn = r.OriginalCheckIn?.ToString("HH:mm"),
            OriginalCheckOut = r.OriginalCheckOut?.ToString("HH:mm"),
            OriginalReviewStatus = r.OriginalReviewStatus,
            ProposedCheckIn = r.ProposedCheckIn.ToString("HH:mm"),
            ProposedCheckOut = r.ProposedCheckOut.ToString("HH:mm"),
            ProposedHours = AttendanceRules.CalcWorkedHours(r.ProposedCheckIn, r.ProposedCheckOut),
            ApprovedCheckIn = r.ApprovedCheckIn?.ToString("HH:mm"),
            ApprovedCheckOut = r.ApprovedCheckOut?.ToString("HH:mm"),
            ApprovedHours = approvedHours,
            Reason = r.Reason,
            Status = r.Status,
            RequestedByName = r.RequestedBy?.Employee?.FullName ?? r.RequestedBy?.Username ?? "",
            RequestedAt = DateTime.SpecifyKind(r.RequestedAt, DateTimeKind.Utc),
            ReviewedByName = r.ReviewedBy != null ? (r.ReviewedBy.Employee?.FullName ?? r.ReviewedBy.Username) : null,
            ReviewedAt = r.ReviewedAt.HasValue ? DateTime.SpecifyKind(r.ReviewedAt.Value, DateTimeKind.Utc) : null,
            ReviewNote = r.ReviewNote,
        };
    }
}
