using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Employee;

namespace WorkforceManagement.Api.Services;

public class SalaryChangeException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public class SalaryChangeRequestService(AppDbContext db)
{
    public static DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh")));
    public static DateOnly MonthStart => new(Today.Year, Today.Month, 1);
    [System.Diagnostics.CodeAnalysis.DoesNotReturn]
    private static void Fail(int code, string message) => throw new SalaryChangeException(code, message);
    private static int Actor(ClaimsPrincipal user) => int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");
    private static bool Admin(ClaimsPrincipal user) => user.IsInRole("Admin");

    // Every writer of the employee salary timeline takes this row lock in its transaction.
    public static async Task LockEmployeeAsync(AppDbContext db, int employeeId)
    {
        var rows = db.Database.IsSqlServer()
            ? await db.Employees.FromSqlInterpolated($"SELECT * FROM [Employees] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {employeeId}").AsNoTracking().ToListAsync()
            : await db.Employees.FromSqlInterpolated($"SELECT * FROM \"Employees\" WHERE \"Id\" = {employeeId} FOR UPDATE").AsNoTracking().ToListAsync();
        if (rows.Count == 0) Fail(404, "Không tìm thấy nhân viên.");
    }

    private async Task<int> CheckManagerAsync(ClaimsPrincipal user, int employeeId)
    {
        if (!user.IsInRole("Manager")) Fail(403, "Chỉ quản lý được gửi đề xuất.");
        var scope = new UserStoreScope(db, user);
        if (scope.EmployeeId == employeeId) Fail(403, "Không được đề xuất lương của chính mình.");
        var ids = await scope.GetManagedStoreIdsAsync() ?? [];
        var emp = await db.Employees.AsNoTracking().SingleOrDefaultAsync(e => e.Id == employeeId);
        if (emp == null || !emp.IsActive) Fail(404, "Không tìm thấy nhân viên đang làm.");
        var storeId = await db.EmployeeStores.Where(es => es.EmployeeId == employeeId && ids.Contains(es.StoreId))
            .OrderByDescending(es => es.StoreId == emp!.PrimaryStoreId).Select(es => (int?)es.StoreId).FirstOrDefaultAsync();
        if (!storeId.HasValue) Fail(403, "Không có quyền đề xuất lương nhân viên này.");
        return storeId!.Value;
    }

    private IQueryable<SalaryChangeRequest> Visible(ClaimsPrincipal user, List<int>? ids) => db.SalaryChangeRequests
        .Where(r => Admin(user) || (ids != null && ids.Contains(r.StoreIdAtSubmission)
            && db.EmployeeStores.Any(es => es.EmployeeId == r.EmployeeId && ids.Contains(es.StoreId))));

    private IQueryable<SalaryChangeRequest> WithNames(IQueryable<SalaryChangeRequest> query) => query
        .Include(r => r.Employee).Include(r => r.Store).Include(r => r.RequestedBy).ThenInclude(u => u.Employee)
        .Include(r => r.ReviewedBy).ThenInclude(u => u!.Employee);

    public async Task<object> ListAsync(ClaimsPrincipal user, string? status, int? storeId, int? employeeId, int page, int pageSize)
    {
        if (!Admin(user) && !user.IsInRole("Manager")) Fail(403, "Không có quyền xem đề xuất.");
        if (!string.IsNullOrEmpty(status) && status is not ("Pending" or "Approved" or "Rejected")) Fail(400, "Trạng thái không hợp lệ.");
        var ids = await new UserStoreScope(db, user).GetManagedStoreIdsAsync();
        var q = Visible(user, ids).AsNoTracking();
        var hasInitialSalaryRequest = employeeId.HasValue && await q.AnyAsync(r => r.EmployeeId == employeeId && r.Kind == "Initial");
        if (status != null && status != "") q = q.Where(r => r.Status == status);
        if (storeId.HasValue) q = q.Where(r => r.StoreIdAtSubmission == storeId);
        if (employeeId.HasValue) q = q.Where(r => r.EmployeeId == employeeId);
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await q.CountAsync();
        var rows = await WithNames(q).OrderByDescending(r => r.RequestedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new { items = rows.Select(Map).ToList(), total, page, pageSize, hasInitialSalaryRequest };
    }

    public async Task<SalaryChangeRequestDto> GetAsync(ClaimsPrincipal user, int id)
    {
        var ids = await new UserStoreScope(db, user).GetManagedStoreIdsAsync();
        var row = await WithNames(Visible(user, ids).AsNoTracking()).SingleOrDefaultAsync(r => r.Id == id);
        if (row == null) Fail(404, "Không tìm thấy đề xuất.");
        return Map(row!);
    }

    private static string Fingerprint(List<SalaryCoefficient> rows) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        string.Join("|", rows.OrderBy(r => r.Id).Select(r => FormattableString.Invariant(
            $"{r.Id}:{r.BaseSalaryPerHour:G29}:{r.SalaryType}:{r.Coefficient:G29}:{r.EffectiveFrom:yyyy-MM-dd}"))))));

    private async Task<(int Tenure, decimal Hours)> EligibilityAsync(int employeeId, SalaryGrade grade)
    {
        var emp = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == employeeId);
        if (!emp.IsActive) Fail(409, "Nhân viên đã ngừng làm việc.");
        int tenure = (int)((Today.ToDateTime(TimeOnly.MinValue) - emp.StartDate.ToDateTime(TimeOnly.MinValue)).TotalDays / 30.44);
        var attendance = await db.Attendances.AsNoTracking().Where(a => a.EmployeeId == employeeId && a.CheckOut != null)
            .Select(a => new { a.CheckIn, a.CheckOut }).ToListAsync();
        decimal hours = attendance.Sum(a => (decimal)(a.CheckOut!.Value - a.CheckIn).TotalHours);
        var errors = new List<string>();
        if (tenure < grade.MinTenureMonths) errors.Add($"Thâm niên chưa đủ: cần {grade.MinTenureMonths} tháng, hiện tại {tenure} tháng.");
        if (hours < grade.MinWorkedHours) errors.Add($"Tổng giờ làm chưa đủ: cần {grade.MinWorkedHours} giờ, hiện tại {hours:0.##} giờ.");
        if (errors.Count > 0) Fail(400, $"Nhân viên chưa đủ điều kiện áp dụng bậc lương {grade.Code}. {string.Join(" ", errors)}");
        return (tenure, hours);
    }

    private async Task<SalaryGrade?> LockGradeAsync(int id)
    {
        var rows = db.Database.IsSqlServer()
            ? await db.SalaryGrades.FromSqlInterpolated($"SELECT * FROM [SalaryGrades] WITH (HOLDLOCK) WHERE [Id] = {id}").AsNoTracking().ToListAsync()
            : await db.SalaryGrades.FromSqlInterpolated($"SELECT * FROM \"SalaryGrades\" WHERE \"Id\" = {id} FOR SHARE").AsNoTracking().ToListAsync();
        return rows.SingleOrDefault();
    }

    public async Task<SalaryChangeRequest> CreateAsync(ClaimsPrincipal user, int employeeId, CreateSalaryChangeRequestDto dto, bool initial = false)
    {
        // Initial is only called from employee creation, already inside its transaction.
        var ownsTransaction = db.Database.CurrentTransaction == null;
        await using var tx = ownsTransaction ? await db.Database.BeginTransactionAsync() : null;
        await LockEmployeeAsync(db, employeeId);
        var storeId = await CheckManagerAsync(user, employeeId);
        var salaries = await db.SalaryCoefficients.AsNoTracking().Where(s => s.EmployeeId == employeeId).ToListAsync();
        // Rejected initial proposals can be submitted again for the current month.
        // Kind is inferred from committed salary data, never accepted from the client.
        initial = initial || (salaries.Count == 0 && await db.SalaryChangeRequests.AnyAsync(r => r.EmployeeId == employeeId && r.Kind == "Initial"));
        var reason = dto.Reason.Trim();
        if (reason.Length is < 1 or > 2000 || dto.ClientRequestId == Guid.Empty) Fail(400, "Cần lý do đề xuất (tối đa 2000 ký tự) và mã yêu cầu hợp lệ.");
        if (!DateOnly.TryParseExact(dto.EffectiveFrom, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var effective)
            || effective.Day != 1) Fail(400, "Ngày áp dụng phải là ngày 1, định dạng yyyy-MM-dd.");
        var existing = await db.SalaryChangeRequests.AsNoTracking().SingleOrDefaultAsync(r => r.RequestedByUserId == Actor(user) && r.ClientRequestId == dto.ClientRequestId);
        if (existing != null)
        {
            if (existing.EmployeeId != employeeId || existing.SalaryGradeId != dto.SalaryGradeId || existing.EffectiveFrom != effective || existing.Reason != reason)
                Fail(409, "Mã yêu cầu đã dùng với nội dung khác.");
            return existing;
        }
        if (effective < (initial ? MonthStart : MonthStart.AddMonths(1)))
            Fail(400, initial ? "Ngày lương khởi tạo phải từ đầu tháng hiện tại." : "Quản lý chỉ được đề xuất từ ngày 1 tháng sau.");
        if (await db.SalaryChangeRequests.AnyAsync(r => r.EmployeeId == employeeId && r.Status == "Pending")) Fail(409, "Nhân viên đã có đề xuất đang chờ duyệt.");
        var grade = await LockGradeAsync(dto.SalaryGradeId);
        if (grade == null || !grade.IsActive || grade.Value <= 0 || grade.Type is not ("Hourly" or "Monthly")) Fail(400, "Bậc lương không hợp lệ hoặc ngừng hoạt động.");
        var (tenure, hours) = await EligibilityAsync(employeeId, grade!);
        if (salaries.Any(s => s.EffectiveFrom == effective)) Fail(409, "Đã có bản lương tại tháng đề xuất. Admin cần kiểm tra bản hiện có.");
        var baseline = salaries.Where(s => s.EffectiveFrom <= Today).OrderByDescending(s => s.EffectiveFrom).ThenByDescending(s => s.CreatedAt).FirstOrDefault();
        var row = new SalaryChangeRequest {
            EmployeeId = employeeId, StoreIdAtSubmission = storeId, Kind = initial ? "Initial" : "Raise",
            SalaryGradeId = grade!.Id, GradeCodeSnapshot = grade.Code, ProposedBaseSalaryPerHour = grade.Value,
            ProposedSalaryType = grade.Type, EffectiveFrom = effective, Reason = reason,
            BaselineFingerprint = Fingerprint(salaries), PreviousBaseSalaryPerHour = baseline?.BaseSalaryPerHour,
            BaselineSalaryCoefficientId = baseline?.Id, PreviousEffectiveFrom = baseline?.EffectiveFrom,
            PreviousSalaryType = baseline?.SalaryType, PreviousCoefficient = baseline?.Coefficient,
            MinTenureMonthsSnapshot = grade.MinTenureMonths, MinWorkedHoursSnapshot = grade.MinWorkedHours,
            TenureMonthsAtSubmission = tenure, WorkedHoursAtSubmission = hours,
            RequestedByUserId = Actor(user), ClientRequestId = dto.ClientRequestId
        };
        db.SalaryChangeRequests.Add(row);
        await db.SaveChangesAsync();
        if (tx != null) await tx.CommitAsync();
        return row;
    }

    public async Task<SalaryChangeRequestDto> ReviewAsync(ClaimsPrincipal user, int id, bool approve, string? reason)
    {
        if (!Admin(user)) Fail(403, "Chỉ Admin được duyệt hoặc từ chối.");
        if (!approve && (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 2000)) Fail(400, "Cần lý do từ chối, tối đa 2000 ký tự.");
        var employeeId = await db.SalaryChangeRequests.Where(r => r.Id == id).Select(r => (int?)r.EmployeeId).SingleOrDefaultAsync();
        if (!employeeId.HasValue) Fail(404, "Không tìm thấy đề xuất.");
        await using var tx = await db.Database.BeginTransactionAsync();
        await LockEmployeeAsync(db, employeeId!.Value);
        var row = await db.SalaryChangeRequests.SingleAsync(r => r.Id == id);
        if (row.Status != "Pending")
        {
            if (approve && row.Status == "Approved") return await GetAsync(user, id);
            Fail(409, "Đề xuất đã được xử lý. Vui lòng tải lại.");
        }
        if (approve)
        {
            if (row.EffectiveFrom < MonthStart) Fail(409, "Tháng áp dụng đã qua. Cần từ chối và gửi lại đề xuất.");
            var grade = await LockGradeAsync(row.SalaryGradeId);
            if (grade == null || !grade.IsActive || grade.Code != row.GradeCodeSnapshot || grade.Value != row.ProposedBaseSalaryPerHour || grade.Type != row.ProposedSalaryType
                || grade.MinTenureMonths != row.MinTenureMonthsSnapshot || grade.MinWorkedHours != row.MinWorkedHoursSnapshot)
                Fail(409, "Cấu hình bậc lương đã thay đổi. Cần từ chối và gửi lại đề xuất.");
            await EligibilityAsync(row.EmployeeId, grade);
            var salaries = await db.SalaryCoefficients.AsNoTracking().Where(s => s.EmployeeId == row.EmployeeId).ToListAsync();
            if (Fingerprint(salaries) != row.BaselineFingerprint || salaries.Any(s => s.EffectiveFrom == row.EffectiveFrom))
                Fail(409, "Lịch sử lương đã thay đổi. Cần từ chối và gửi lại đề xuất.");
            var salary = new SalaryCoefficient { EmployeeId = row.EmployeeId, BaseSalaryPerHour = row.ProposedBaseSalaryPerHour,
                SalaryType = row.ProposedSalaryType, Coefficient = row.ProposedCoefficient, EffectiveFrom = row.EffectiveFrom,
                // Full reason stays in the request (2000 chars); legacy salary Note is only 500 chars.
                CreatedBy = Actor(user), Note = $"Duyệt đề xuất bậc lương #{row.Id}." };
            db.SalaryCoefficients.Add(salary);
            await db.SaveChangesAsync();
            row.AppliedSalaryCoefficientId = salary.Id;
        }
        row.Status = approve ? "Approved" : "Rejected";
        row.ReviewedByUserId = Actor(user); row.ReviewedAt = DateTime.UtcNow;
        row.RejectionReason = approve ? null : reason!.Trim();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return await GetAsync(user, id);
    }

    private static SalaryChangeRequestDto Map(SalaryChangeRequest r) => new() {
        Id = r.Id, EmployeeId = r.EmployeeId, EmployeeCode = r.Employee.EmployeeCode, EmployeeName = r.Employee.FullName,
        StoreId = r.StoreIdAtSubmission, StoreName = r.Store.Name, Kind = r.Kind, GradeCode = r.GradeCodeSnapshot,
        BaselineSalaryCoefficientId = r.BaselineSalaryCoefficientId, PreviousEffectiveFrom = r.PreviousEffectiveFrom?.ToString("yyyy-MM-dd"),
        PreviousBaseSalaryPerHour = r.PreviousBaseSalaryPerHour, PreviousSalaryType = r.PreviousSalaryType, PreviousCoefficient = r.PreviousCoefficient,
        ProposedBaseSalaryPerHour = r.ProposedBaseSalaryPerHour, ProposedSalaryType = r.ProposedSalaryType, ProposedCoefficient = r.ProposedCoefficient,
        EffectiveFrom = r.EffectiveFrom.ToString("yyyy-MM-dd"), Reason = r.Reason,
        RequestedByName = r.RequestedBy.Employee?.FullName ?? r.RequestedBy.Username, RequestedAt = DateTime.SpecifyKind(r.RequestedAt, DateTimeKind.Utc),
        Status = r.Status, ReviewedByName = r.ReviewedBy?.Employee?.FullName ?? r.ReviewedBy?.Username,
        ReviewedAt = r.ReviewedAt.HasValue ? DateTime.SpecifyKind(r.ReviewedAt.Value, DateTimeKind.Utc) : null, RejectionReason = r.RejectionReason, AppliedSalaryCoefficientId = r.AppliedSalaryCoefficientId,
        MinTenureMonths = r.MinTenureMonthsSnapshot, MinWorkedHours = r.MinWorkedHoursSnapshot,
        TenureMonthsAtSubmission = r.TenureMonthsAtSubmission, WorkedHoursAtSubmission = r.WorkedHoursAtSubmission
    };
}
