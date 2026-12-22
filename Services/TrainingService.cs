using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Training;

namespace WorkforceManagement.Api.Services;

public sealed class TrainingException : Exception
{
    public int StatusCode { get; }
    public TrainingException(int statusCode, string message) : base(message) => StatusCode = statusCode;
}
public sealed class TrainingLimits
{
    public int MaxBlocks { get; set; } = 50;
    public long MaxVideoBytes { get; set; } = 100 * 1024 * 1024;
    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;
    public int MaxImagePixels { get; set; } = 20000000;
    public int MaxQuestions { get; set; } = 100;
    public int MaxOptionsPerQuestion { get; set; } = 10;
    public int MaxQuestionLength { get; set; } = 2000;
    public int MaxOptionLength { get; set; } = 1000;
    public int MaxExplanationLength { get; set; } = 5000;
    public int MaxAudienceSize { get; set; } = 10000;
}
public partial class TrainingService
{
    private bool _v4;
    public void UseV4() => _v4 = true;
    private IQueryable<TrainingCourseRevision> Revisions => _db.TrainingCourseRevisions.Where(r => _v4 || r.ContentFormat == "LegacyV3");
    private IQueryable<TrainingCourseAssignment> Assignments => _db.TrainingCourseAssignments.Where(a => _v4 || a.Revision.ContentFormat == "LegacyV3");
    private readonly AppDbContext _db;
    private readonly TrainingLimits _limits;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public TrainingService(AppDbContext db, IOptions<TrainingLimits> limits)
    {
        _db = db;
        _limits = limits.Value;
    }
    private sealed record Actor(int UserId, string Role, int? EmployeeId, ClaimsPrincipal Principal);
    private async Task<Actor> ResolveActor(ClaimsPrincipal principal, string permission)
    {
        var claim = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
        if (!int.TryParse(claim, out var userId) || userId <= 0) throw Error(403, "Tài khoản không hợp lệ.");
        var user = await _db.Users.AsNoTracking().Include(u => u.Employee).SingleOrDefaultAsync(u => u.Id == userId);
        if (user == null || !user.IsActive || user.Employee is { IsActive: false })
            throw Error(403, "Tài khoản đã bị vô hiệu hóa.");
        var employeeId = user.Employee?.Id;
        var employeeClaim = principal.FindFirstValue("employeeId");
        if (!string.IsNullOrEmpty(employeeClaim) && (!int.TryParse(employeeClaim, out var tokenEmployee) || tokenEmployee != employeeId))
            throw Error(403, "Thông tin nhân viên trong phiên đăng nhập không còn hợp lệ.");
        if (permission == "Admin" && user.Role != "Admin") throw Error(403, "Chỉ Admin được thực hiện thao tác này.");
        if (permission == "Report" && user.Role is not ("Admin" or "Manager")) throw Error(403, "Không có quyền xem báo cáo.");
        if (permission == "Learner" && (user.Role is not ("Employee" or "Manager") || !employeeId.HasValue))
            throw Error(403, "Cần tài khoản nhân viên đang hoạt động.");
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id.ToString()), new(ClaimTypes.Role, user.Role) };
        if (employeeId.HasValue) claims.Add(new("employeeId", employeeId.Value.ToString()));
        return new(user.Id, user.Role, employeeId, new ClaimsPrincipal(new ClaimsIdentity(claims, "TrainingDatabase")));
    }
    private static TrainingException Error(int status, string message) => new(status, message);
    private static void Check([DoesNotReturnIf(false)] bool condition, string message, int status = 400) { if (!condition) throw Error(status, message); }
    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, Json))));
    private static string NewStamp() => Guid.NewGuid().ToString("N");
    private static DateTime? Utc(DateTime? value) => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null;
    private static void Key(string? value) => Check(!string.IsNullOrWhiteSpace(value) && value.Length <= 64, "RequestKey bắt buộc, tối đa 64 ký tự.");
    private static object Receipt(string json) => JsonSerializer.Deserialize<JsonElement>(json, Json);
    private static void Page(int page, int size) => Check(page > 0 && size is > 0 and <= 100 && (long)(page - 1) * size <= int.MaxValue, "Phân trang không hợp lệ (pageSize 1–100).");
    private async Task<IDbContextTransaction> BeginMutation()
    {
        if (!_db.Database.IsSqlServer()) throw Error(503, "Module đào tạo cần SQL Server đã được nâng cấp schema; provider này chưa được kiểm chứng cho thao tác ghi.");
        return await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
    }
    private async Task LockRevision(int revisionId)
    {
        if (!_v4 && await _db.TrainingCourseRevisions.AnyAsync(r => r.Id == revisionId && r.ContentFormat != "LegacyV3")) throw Error(409, "Cần nâng cấp ứng dụng để mở nội dung này.");
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT [Id] FROM [TrainingCourseRevisions] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={revisionId}");
    }
    private async Task<TrainingCourseAssignment> LockAssignment(int assignmentId)
    {
        // Acquire revision before assignment for every mutation, including archive/assign.
        var revisionId = await _db.TrainingCourseAssignments.FromSqlInterpolated($"SELECT * FROM [TrainingCourseAssignments] WITH (READCOMMITTED) WHERE [Id]={assignmentId}")
            .AsNoTracking().Select(a => (int?)a.RevisionId).SingleOrDefaultAsync();
        if (!revisionId.HasValue) throw Error(404, "Không tìm thấy khóa được giao.");
        await LockRevision(revisionId.Value);
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT [Id] FROM [TrainingCourseAssignments] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={assignmentId}");
        return await _db.TrainingCourseAssignments.Include(a => a.Revision).SingleAsync(a => a.Id == assignmentId);
    }
    private static void Owned(Actor actor, TrainingCourseAssignment assignment)
    {
        if (actor.EmployeeId != assignment.EmployeeId) throw Error(404, "Không tìm thấy khóa được giao.");
    }
    private static string? MutationBlock(TrainingCourseAssignment a, DateTime now)
    {
        if (a.Revision.State != "Published") return "Khóa đã lưu trữ hoặc chưa phát hành.";
        if (a.LatePolicy == "BlockAfterDueDate" && a.EffectiveDueAtUtc.HasValue && now > a.EffectiveDueAtUtc.Value)
            return "Đã quá hạn học khóa này.";
        return null;
    }
    private static void Mutable(TrainingCourseAssignment a)
    {
        var block = MutationBlock(a, DateTime.UtcNow);
        if (block != null) throw Error(409, block);
    }
    private async Task<int?> EffectiveCap(TrainingCourseAssignment a)
    {
        if (!a.Revision.MaxAttempts.HasValue) return null;
        var grants = await _db.TrainingAssignmentAdjustments.Where(x => x.AssignmentId == a.Id && x.Kind == "GrantAttempts").SumAsync(x => (long?)(x.ExtraAttempts ?? 0)) ?? 0;
        var cap = a.Revision.MaxAttempts.Value + grants;
        Check(cap <= int.MaxValue, "Giới hạn lượt vượt phạm vi dữ liệu.", 409);
        return (int)cap;
    }
    private async Task QuizMutable(TrainingCourseAssignment a)
    {
        Check(a.Revision.CompletionMode == "Quiz", "Chương trình này dùng xác nhận đã đọc.");
        Mutable(a);
        if (a.CompletedAt.HasValue) throw Error(409, "Khóa đã đạt.");
        var cap = await EffectiveCap(a);
        if (cap.HasValue && await _db.TrainingQuizAttempts.CountAsync(t => t.AssignmentId == a.Id) >= cap)
            throw Error(409, "Đã hết lượt làm trắc nghiệm.");
    }
    private static string RequiredText(string? value, int max, string label)
    {
        Check(!string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max, $"{label} bắt buộc và tối đa {max} ký tự.");
        return value!.Trim();
    }
    private static string? OptionalText(string? value, int max, string label)
    {
        Check(value == null || value.Trim().Length <= max, $"{label} tối đa {max} ký tự.");
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
    public static string NormalizeYouTube(string value)
    {
        Check(value != null && value.Length <= 2048 && Uri.TryCreate(value, UriKind.Absolute, out _), "URL YouTube không hợp lệ.");
        var uri = new Uri(value!);
        Check(uri.Scheme == "https" && uri.UserInfo.Length == 0 && uri.IsDefaultPort, "Chỉ chấp nhận URL YouTube HTTPS hợp lệ.");
        var host = uri.IdnHost.ToLowerInvariant();
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? id = null;
        if (host == "youtu.be" && parts.Length == 1) id = parts[0];
        if (host is "youtube.com" or "www.youtube.com" or "m.youtube.com")
        {
            if (parts.Length == 1 && parts[0] == "watch")
            {
                var values = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
                if (values.TryGetValue("v", out var video) && video.Count == 1) id = video[0];
            }
            if (parts.Length == 2 && parts[0] is "shorts" or "embed") id = parts[1];
        }
        Check(id != null && Regex.IsMatch(id, "^[A-Za-z0-9_-]{11}$", RegexOptions.CultureInvariant), "URL cần trỏ đến một video YouTube cụ thể.");
        return id!;
    }
    private void ApplyDraft(TrainingCourseRevision revision, TrainingDraftInput input)
    {
        revision.Title = RequiredText(input.Title, 200, "Tiêu đề");
        revision.Description = OptionalText(input.Description, 20000, "Giới thiệu");
        revision.YouTubeVideoId = NormalizeYouTube(input.YouTubeUrl);
        Check(input.PassPercent is >= 1 and <= 100, "Điểm đạt phải từ 1 đến 100%.");
        Check(input.MaxAttempts == null || input.MaxAttempts > 0, "Số lượt phải là số dương hoặc null (không giới hạn).");
        Check(input.FeedbackPolicy is "ScoreOnly" or "ExplanationAfterSubmit", "Cần chọn chính sách phản hồi hợp lệ.");
        Check(input.Questions != null && input.Questions.Count >= 1 && input.Questions.Count <= _limits.MaxQuestions, $"Cần 1–{_limits.MaxQuestions} câu hỏi theo giới hạn hệ thống.");
        revision.PassPercent = input.PassPercent!.Value;
        revision.MaxAttempts = input.MaxAttempts;
        revision.FeedbackPolicy = input.FeedbackPolicy;
        revision.ConcurrencyStamp = NewStamp();
        revision.Questions = input.Questions!.Select((q, i) =>
        {
            Check(q != null && q.Options != null && q.Options.Count >= 2 && q.Options.Count <= _limits.MaxOptionsPerQuestion, $"Mỗi câu cần 2–{_limits.MaxOptionsPerQuestion} lựa chọn.");
            Check(q!.Options.Count(o => o != null && o.IsCorrect) == 1, "Mỗi câu phải có đúng một đáp án đúng.");
            return new TrainingQuestion
            {
                SortOrder = i + 1, Text = RequiredText(q.Text, _limits.MaxQuestionLength, "Câu hỏi"),
                Explanation = OptionalText(q.Explanation, _limits.MaxExplanationLength, "Giải thích"),
                Options = q.Options.Select((o, j) => new TrainingOption { SortOrder = j + 1, Text = RequiredText(o?.Text, _limits.MaxOptionLength, "Lựa chọn"), IsCorrect = o!.IsCorrect }).ToList()
            };
        }).ToList();
    }
    private IQueryable<TrainingCourseRevision> RevisionGraph() => Revisions.Include(r => r.Questions).ThenInclude(q => q.Options).Include(r => r.Blocks).AsSplitQuery();
    private static object DraftOutput(TrainingCourseRevision r) => new
    {
        CourseId = r.CourseId, RevisionId = r.Id, r.RevisionNumber, r.State, r.Title, r.Description,
        r.YouTubeVideoId, YouTubeUrl = $"https://www.youtube.com/watch?v={r.YouTubeVideoId}", r.PassPercent, r.MaxAttempts,
        r.FeedbackPolicy, r.ContentFormat, r.CompletionMode, Blocks = ContentOutput(r), r.ConcurrencyStamp, CreatedAt = Utc(r.CreatedAt), PublishedAt = Utc(r.PublishedAt),
        Questions = r.Questions.OrderBy(q => q.SortOrder).Select(q => new { q.Id, q.SortOrder, q.Text, q.Explanation,
            Options = q.Options.OrderBy(o => o.SortOrder).Select(o => new { o.Id, o.SortOrder, o.Text, o.IsCorrect }) })
    };
}
