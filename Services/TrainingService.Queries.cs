using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Training;

namespace WorkforceManagement.Api.Services;

public partial class TrainingService
{
    private Expression<Func<TrainingCourseAssignment, string>> StatusExpression() => a =>
        a.CompletedAt != null ? (_v4 ? "Completed" : "Passed") :
        _db.TrainingQuizDraftAnswers.Any(d => d.AssignmentId == a.Id) ||
        (a.QuizStartedAt != null && !_db.TrainingQuizAttempts.Any(t => t.AssignmentId == a.Id && t.SubmittedAt >= a.QuizStartedAt)) ? "Answering" :
        _db.TrainingQuizAttempts.Any(t => t.AssignmentId == a.Id) ? "NotPassed" :
        a.StartedAt != null ? (_v4 ? "InProgress" : "Watching") : "NotStarted";
    private IQueryable<TrainingCourseAssignment> FilterStatus(IQueryable<TrainingCourseAssignment> query, string? status)
    {
        if (string.IsNullOrEmpty(status)) return query;
        Check(status is "Passed" or "Answering" or "NotPassed" or "Watching" or "NotStarted" or "Completed" or "InProgress", "Trạng thái lọc không hợp lệ.");
        var selector = StatusExpression();
        return query.Where(Expression.Lambda<Func<TrainingCourseAssignment, bool>>(Expression.Equal(selector.Body, Expression.Constant(status)), selector.Parameters));
    }
    private async Task<(IQueryable<TrainingCourseAssignment> Query, List<int>? Stores)> ReportScope(Actor actor, TrainingReportQuery input)
    {
        var scope = new UserStoreScope(_db, actor.Principal);
        var stores = await scope.GetManagedStoreIdsAsync();
        if (input.StoreId.HasValue && stores != null && !stores.Contains(input.StoreId.Value)) throw Error(403, "Không có quyền xem cửa hàng này.");
        var query = Assignments.AsNoTracking().AsQueryable();
        if (stores != null) query = query.Where(a => a.Stores.Any(s => stores.Contains(s.StoreId)));
        if (input.StoreId.HasValue) query = query.Where(a => a.Stores.Any(s => s.StoreId == input.StoreId));
        if (input.RevisionId.HasValue) query = query.Where(a => a.RevisionId == input.RevisionId);
        if (input.EmployeeId.HasValue) query = query.Where(a => a.EmployeeId == input.EmployeeId);
        if (input.Active.HasValue) query = query.Where(a => (a.Employee.IsActive && a.Employee.User.IsActive) == input.Active);
        return (FilterStatus(query, input.Status), stores);
    }
    private sealed class AssignmentStats
    {
        public int Id { get; set; }
        public int QuestionCount { get; set; }
        public int DraftCount { get; set; }
        public int AttemptCount { get; set; }
        public int? LastCorrect { get; set; }
        public int? LastTotal { get; set; }
        public string Status { get; set; } = "";
    }
    private async Task<List<TrainingSummaryDto>> Summaries(IQueryable<TrainingCourseAssignment> pageQuery, List<int>? visibleStores = null)
    {
        var assignments = await pageQuery.Include(a => a.Revision).Include(a => a.Stores).AsSplitQuery().ToListAsync();
        if (assignments.Count == 0) return new();
        var ids = assignments.Select(a => a.Id).ToList();
        var stats = await Assignments.AsNoTracking().Where(a => ids.Contains(a.Id)).Select(a => new AssignmentStats
        {
            Id = a.Id, QuestionCount = a.Revision.Questions.Count,
            DraftCount = _db.TrainingQuizDraftAnswers.Count(d => d.AssignmentId == a.Id),
            AttemptCount = _db.TrainingQuizAttempts.Count(t => t.AssignmentId == a.Id),
            LastCorrect = _db.TrainingQuizAttempts.Where(t => t.AssignmentId == a.Id).OrderByDescending(t => t.Id).Select(t => (int?)t.CorrectCount).FirstOrDefault(),
            LastTotal = _db.TrainingQuizAttempts.Where(t => t.AssignmentId == a.Id).OrderByDescending(t => t.Id).Select(t => (int?)t.QuestionCount).FirstOrDefault(),
            Status = a.CompletedAt != null ? "Passed" : _db.TrainingQuizDraftAnswers.Any(d => d.AssignmentId == a.Id) ||
                (a.QuizStartedAt != null && !_db.TrainingQuizAttempts.Any(t => t.AssignmentId == a.Id && t.SubmittedAt >= a.QuizStartedAt)) ? "Answering" :
                _db.TrainingQuizAttempts.Any(t => t.AssignmentId == a.Id) ? "NotPassed" : a.StartedAt != null ? "Watching" : "NotStarted"
        }).ToDictionaryAsync(x => x.Id);
        return assignments.Select(a =>
        {
            var dto = new TrainingSummaryDto(); PopulateSummary(dto, a, stats[a.Id], visibleStores); if (_v4) NormalizeSummary(dto); return dto;
        }).ToList();
    }
    private static void PopulateSummary(TrainingSummaryDto dto, TrainingCourseAssignment a, AssignmentStats stats, List<int>? visibleStores)
    {
        dto.AssignmentId = a.Id; dto.CourseId = a.Revision.CourseId; dto.RevisionId = a.RevisionId; dto.RevisionNumber = a.Revision.RevisionNumber;
        dto.Title = a.Revision.Title; dto.RevisionState = a.Revision.State; dto.LearningStatus = stats.Status;
        dto.EmployeeId = a.EmployeeId; dto.EmployeeCode = a.EmployeeCodeSnapshot; dto.EmployeeName = a.EmployeeNameSnapshot;
        dto.Stores = a.Stores.Where(s => visibleStores == null || visibleStores.Contains(s.StoreId)).OrderBy(s => s.StoreId)
            .Select(s => new { s.StoreId, StoreName = s.StoreNameSnapshot }).ToArray();
        dto.StartedAt = Utc(a.StartedAt); dto.LastActivityAt = Utc(a.LastActivityAt); dto.LastVideoPositionSeconds = a.LastVideoPositionSeconds;
        dto.VideoDurationSeconds = a.VideoDurationSeconds; dto.VideoEndedAt = Utc(a.VideoEndedAt); dto.QuizStartedAt = Utc(a.QuizStartedAt);
        dto.DraftAnsweredCount = stats.DraftCount; dto.QuestionCount = stats.QuestionCount; dto.AttemptCount = stats.AttemptCount;
        dto.LastScorePercent = stats.LastTotal is > 0 ? Math.Round(stats.LastCorrect!.Value * 100d / stats.LastTotal.Value, 2) : null;
        dto.ContentFormat=a.Revision.ContentFormat; dto.CompletionMode=a.Revision.CompletionMode; dto.AcknowledgedAt=Utc(a.AcknowledgedAt);
        dto.CompletionOutcome=a.CompletedAt.HasValue ? (a.Revision.CompletionMode=="Quiz" ? "QuizPassed" : "Acknowledged") : null;
        dto.IsPassed = a.CompletedAt.HasValue && a.Revision.CompletionMode=="Quiz"; dto.CompletedAt = Utc(a.CompletedAt); dto.DueAtUtc = Utc(a.EffectiveDueAtUtc); dto.LatePolicy = a.LatePolicy; dto.WasLate = a.WasLate;
    }
    public async Task<object> MyCourses(ClaimsPrincipal user, int page, int pageSize, string view = "all")
    {
        var actor = await ResolveActor(user, "Learner"); Page(page, pageSize);
        Check(view is "pending" or "complete" or "all", "Bộ lọc khóa cá nhân không hợp lệ.");
        var query = Assignments.AsNoTracking().Where(a => a.EmployeeId == actor.EmployeeId);
        if (view == "pending") query = query.Where(a => a.Revision.State == "Published" && a.CompletedAt == null);
        if (view == "complete") query = query.Where(a => a.CompletedAt != null);
        var total = await query.CountAsync();
        var items = await Summaries(query.OrderByDescending(a => a.AssignedAt).ThenByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize));
        return new { items, total, page, pageSize };
    }
    public async Task<object> MyCount(ClaimsPrincipal user)
    {
        var actor = await ResolveActor(user, "Learner");
        return new { Count = await Assignments.CountAsync(a => a.EmployeeId == actor.EmployeeId && a.Revision.State == "Published" && a.CompletedAt == null) };
    }
    public async Task<object> Reports(ClaimsPrincipal user, TrainingReportQuery input)
    {
        var actor = await ResolveActor(user, "Report"); Page(input.Page, input.PageSize);
        var (query, stores) = await ReportScope(actor, input);
        // SQL Server cannot GROUP BY a CASE expression containing correlated EXISTS.
        // Read only the status projection (no answers/entities) and aggregate that compact set.
        var states = await query.Select(a => new { Completed = a.CompletedAt != null, a.Revision.CompletionMode, Draft = _db.TrainingQuizDraftAnswers.Any(d => d.AssignmentId == a.Id), Answering = a.QuizStartedAt != null && !_db.TrainingQuizAttempts.Any(t => t.AssignmentId == a.Id && t.SubmittedAt >= a.QuizStartedAt), Attempted = _db.TrainingQuizAttempts.Any(t => t.AssignmentId == a.Id), Started = a.StartedAt != null }).ToListAsync();
        var statuses = states.Select(a => a.Completed ? (_v4 ? "Completed" : "Passed") : a.Draft || a.Answering ? "Answering" : a.Attempted ? "NotPassed" : a.Started ? (_v4 ? "InProgress" : "Watching") : "NotStarted");
        var counts = statuses.GroupBy(s => s).ToDictionary(g => g.Key, g => g.Count());
        var total = counts.Values.Sum();
        var items = await Summaries(query.OrderByDescending(a => a.AssignedAt).ThenByDescending(a => a.Id).Skip((input.Page - 1) * input.PageSize).Take(input.PageSize), stores);
        if (_v4) { var acknowledged = states.Count(a=>a.Completed && a.CompletionMode=="Acknowledgement"); var completed=counts.GetValueOrDefault("Completed"); return new { items,total,input.Page,input.PageSize,Totals=new { Assigned=total,NotStarted=counts.GetValueOrDefault("NotStarted"),InProgress=counts.GetValueOrDefault("InProgress"),Answering=counts.GetValueOrDefault("Answering"),NotPassed=counts.GetValueOrDefault("NotPassed"),QuizPassed=completed-acknowledged,Acknowledged=acknowledged,Completed=completed } }; }
        return new { items, total, input.Page, input.PageSize,
            Totals = new { Assigned = total, NotStarted = counts.GetValueOrDefault("NotStarted"), Watching = counts.GetValueOrDefault("Watching"),
                Answering = counts.GetValueOrDefault("Answering"), NotPassed = counts.GetValueOrDefault("NotPassed"), Passed = counts.GetValueOrDefault("Passed") } };
    }
    public async Task<object> ReportCourses(ClaimsPrincipal user)
    {
        var actor = await ResolveActor(user, "Report");
        var (query, _) = await ReportScope(actor, new TrainingReportQuery());
        return await query.Select(a => new { a.RevisionId, a.Revision.Title, a.Revision.RevisionNumber }).Distinct().OrderBy(x => x.Title).ThenByDescending(x => x.RevisionNumber).ToListAsync();
    }
    public async Task<object> LearnerDetail(ClaimsPrincipal user, int id)
    {
        var actor = await ResolveActor(user, "Learner");
        var assignment = await Assignments.AsNoTracking().Include(a => a.Revision).Include(a => a.Stores).AsSplitQuery().SingleOrDefaultAsync(a => a.Id == id && a.EmployeeId == actor.EmployeeId);
        if (assignment == null) throw Error(404, "Không tìm thấy khóa được giao.");
        return await Detail(assignment, false);
    }
    public async Task<object> AdminTracking(ClaimsPrincipal user, int id)
    {
        await ResolveActor(user, "Admin");
        var assignment = await Assignments.AsNoTracking().Include(a => a.Revision).Include(a => a.Stores).AsSplitQuery().SingleOrDefaultAsync(a => a.Id == id);
        if (assignment == null) throw Error(404, "Không tìm thấy khóa được giao.");
        return await Detail(assignment, true);
    }
    private async Task<TrainingDetailDto> Detail(TrainingCourseAssignment a, bool admin)
    {
        var revision = await RevisionGraph().AsNoTracking().SingleAsync(r => r.Id == a.RevisionId);
        var drafts = await _db.TrainingQuizDraftAnswers.AsNoTracking().Where(d => d.AssignmentId == a.Id).OrderBy(d => d.QuestionId).ToListAsync();
        var attempts = await _db.TrainingQuizAttempts.AsNoTracking().Include(t => t.Answers).Where(t => t.AssignmentId == a.Id).OrderByDescending(t => t.Id).AsSplitQuery().ToListAsync();
        var last = attempts.FirstOrDefault();
        var status = a.CompletedAt != null ? "Passed" : drafts.Count > 0 || a.QuizStartedAt.HasValue && (last == null || a.QuizStartedAt > last.SubmittedAt) ? "Answering" :
            attempts.Count > 0 ? "NotPassed" : a.StartedAt.HasValue ? "Watching" : "NotStarted";
        var stats = new AssignmentStats { QuestionCount = revision.Questions.Count, DraftCount = drafts.Count, AttemptCount = attempts.Count,
            LastCorrect = last?.CorrectCount, LastTotal = last?.QuestionCount, Status = status };
        TrainingDetailDto dto = admin ? new TrainingAdminTrackingDto() : new TrainingDetailDto();
        PopulateSummary(dto, a, stats, null);
        dto.Description = revision.Description; dto.YouTubeVideoId = revision.YouTubeVideoId; dto.PassPercent = revision.PassPercent;
        dto.MaxAttempts = revision.MaxAttempts; dto.EffectiveMaxAttempts = await EffectiveCap(a); dto.FeedbackPolicy = revision.FeedbackPolicy;
        dto.CanMutate = MutationBlock(a, DateTime.UtcNow) == null;
        dto.BlockReason = MutationBlock(a, DateTime.UtcNow) ?? (a.CompletedAt.HasValue ? (revision.CompletionMode=="Quiz" ? "Khóa đã đạt." : "Đã xác nhận đọc.") : dto.EffectiveMaxAttempts.HasValue && attempts.Count >= dto.EffectiveMaxAttempts ? "Đã hết lượt làm trắc nghiệm." : null);
        dto.CanSubmit = revision.CompletionMode=="Quiz" && dto.BlockReason == null;
        dto.CanAcknowledge = revision.CompletionMode=="Acknowledgement" && dto.CanMutate && a.CompletedAt==null;
        dto.AcknowledgedByUserId=a.AcknowledgedByUserId; dto.DraftEpoch = a.DraftEpoch; dto.DraftVersion = a.DraftVersion;
        if (admin)
        {
            dto.DraftAnswers = drafts.Select(d => new { d.QuestionId, OptionId = d.SelectedOptionId, UpdatedAt = Utc(d.UpdatedAt) }).ToArray();
            dto.Questions = revision.Questions.OrderBy(q => q.SortOrder).Select(q => new { q.Id, q.Text, q.SortOrder, q.Explanation,
                Options = q.Options.OrderBy(o => o.SortOrder).Select(o => new { o.Id, o.Text, o.SortOrder, o.IsCorrect }).ToArray() }).ToArray();
            dto.Attempts = attempts.Select(t => AttemptOutput(t, revision, true)).ToArray();
            var tracking = (TrainingAdminTrackingDto)dto;
            tracking.OriginalDueAtUtc = Utc(a.OriginalDueAtUtc);
            tracking.Adjustments = await _db.TrainingAssignmentAdjustments.AsNoTracking().Where(x => x.AssignmentId == a.Id).OrderByDescending(x => x.Id)
                .Select(x => new { x.Id, x.Kind, x.ExtraAttempts, OldDueAtUtc = Utc(x.OldDueAtUtc), NewDueAtUtc = Utc(x.NewDueAtUtc), x.Reason, x.ActorUserId, CreatedAt = Utc(x.CreatedAt) }).ToListAsync();
        }
        else
        {
            dto.DraftAnswers = drafts.Select(d => new { d.QuestionId, OptionId = d.SelectedOptionId }).ToArray();
            dto.Questions = revision.Questions.OrderBy(q => q.SortOrder).Select(q => new { q.Id, q.Text, q.SortOrder,
                Options = q.Options.OrderBy(o => o.SortOrder).Select(o => new { o.Id, o.Text, o.SortOrder }).ToArray() }).ToArray();
            dto.Attempts = attempts.Select(t => AttemptOutput(t, revision, false)).ToArray();
        }
        if (_v4) { dto.Blocks=ContentOutput(revision); dto.VideoProgress=await _db.TrainingVideoProgress.AsNoTracking().Where(p=>p.AssignmentId==a.Id).OrderBy(p=>p.BlockId).Select(p=>new {p.BlockId,LastVideoPositionSeconds=p.LastPositionSeconds,VideoDurationSeconds=p.DurationSeconds,LastActivityAt=Utc(p.LastActivityAt),VideoEndedAt=Utc(p.EndedAt)}).ToListAsync(); NormalizeSummary(dto); }
        return dto;
    }
    private static void NormalizeSummary(TrainingSummaryDto dto) { dto.LearningStatus=dto.CompletedAt.HasValue ? "Completed" : dto.LearningStatus=="Watching" ? "InProgress" : dto.LearningStatus; }
    public async Task<object> MyAttempts(ClaimsPrincipal user, int id)
    {
        var actor = await ResolveActor(user, "Learner");
        var assignment = await Assignments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id && a.EmployeeId == actor.EmployeeId);
        if (assignment == null) throw Error(404, "Không tìm thấy khóa được giao.");
        var revision = await RevisionGraph().AsNoTracking().SingleAsync(r => r.Id == assignment.RevisionId);
        var attempts = await _db.TrainingQuizAttempts.AsNoTracking().Include(t => t.Answers).Where(t => t.AssignmentId == id).OrderByDescending(t => t.Id).AsSplitQuery().ToListAsync();
        return attempts.Select(t => AttemptOutput(t, revision, false)).ToArray();
    }
}
