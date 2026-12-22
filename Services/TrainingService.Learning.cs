using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Training;

namespace WorkforceManagement.Api.Services;

public partial class TrainingService
{
    public async Task<object> OpenAssignment(ClaimsPrincipal user, int id)
    {
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Learner"); var a = await LockAssignment(id); Owned(actor, a); Mutable(a);
        var now = DateTime.UtcNow; a.StartedAt ??= now; a.LastActivityAt = now;
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return new { StartedAt = Utc(a.StartedAt), LastActivityAt = Utc(a.LastActivityAt) };
    }
    public async Task<object> StartVideoSession(ClaimsPrincipal user, int id)
    {
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Learner"); var a = await LockAssignment(id); Owned(actor, a); Mutable(a);
        Check(a.Revision.ContentFormat=="LegacyV3", "Dùng tiến độ theo từng khối video.",409);
        a.PlaybackSessionId = Guid.NewGuid().ToString("N"); a.LastVideoSequence = 0;
        var now = DateTime.UtcNow; a.StartedAt ??= now; a.LastActivityAt = now;
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return new { SessionId = a.PlaybackSessionId, Sequence = 0 };
    }
    public async Task<object> VideoProgress(ClaimsPrincipal user, int id, TrainingVideoProgressInput input)
    {
        Check(double.IsFinite(input.PositionSeconds) && input.PositionSeconds >= 0, "Vị trí video phải là số hữu hạn không âm.");
        Check(!input.DurationSeconds.HasValue || double.IsFinite(input.DurationSeconds.Value) && input.DurationSeconds > 0, "Thời lượng phải là số hữu hạn lớn hơn 0 hoặc null khi chưa biết.");
        Check(!input.DurationSeconds.HasValue || input.PositionSeconds <= input.DurationSeconds.Value, "Vị trí vượt quá thời lượng video.");
        Check(input.State is "playing" or "paused" or "ended", "Trạng thái player không hợp lệ.");
        Check(input.Sequence > 0 && !string.IsNullOrWhiteSpace(input.SessionId), "Phiên/sequence video không hợp lệ.");
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Learner"); var a = await LockAssignment(id); Owned(actor, a); Mutable(a);
        Check(a.Revision.ContentFormat=="LegacyV3", "Dùng tiến độ theo từng khối video.",409);
        Check(a.PlaybackSessionId == input.SessionId && input.Sequence > a.LastVideoSequence, "Phiên hoặc heartbeat đã cũ. Hãy mở lại video.", 409);
        var duration = input.DurationSeconds ?? a.VideoDurationSeconds;
        Check(!duration.HasValue || input.PositionSeconds <= duration, "Vị trí vượt quá thời lượng đã ghi nhận.");
        a.LastVideoSequence = input.Sequence; a.LastVideoPositionSeconds = input.PositionSeconds;
        if (input.DurationSeconds.HasValue) a.VideoDurationSeconds = input.DurationSeconds;
        var now = DateTime.UtcNow; a.StartedAt ??= now; a.LastActivityAt = now;
        if (input.State == "ended") a.VideoEndedAt = now;
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return new { a.LastVideoPositionSeconds, a.VideoDurationSeconds, LastActivityAt = Utc(a.LastActivityAt), VideoEndedAt = Utc(a.VideoEndedAt) };
    }
    public async Task<object> StartQuiz(ClaimsPrincipal user, int id)
    {
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Learner"); var a = await LockAssignment(id); Owned(actor, a); await QuizMutable(a);
        var now = DateTime.UtcNow;
        if (!a.QuizStartedAt.HasValue || await _db.TrainingQuizAttempts.AnyAsync(t => t.AssignmentId == id && t.SubmittedAt >= a.QuizStartedAt)) a.QuizStartedAt = now;
        a.StartedAt ??= now; a.LastActivityAt = now;
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return new { a.DraftEpoch, a.DraftVersion };
    }
    private static List<TrainingAnswerInput> ValidateAnswers(List<TrainingAnswerInput>? answers, TrainingCourseRevision revision, bool complete)
    {
        Check(answers != null && answers.Count <= revision.Questions.Count, "Danh sách câu trả lời không hợp lệ.");
        Check(answers!.All(a => a != null) && answers.Select(a => a.QuestionId).Distinct().Count() == answers.Count, "Mỗi câu chỉ có một lựa chọn.");
        Check(!complete || answers.Count == revision.Questions.Count, "Cần trả lời đầy đủ các câu hỏi trước khi nộp.");
        var questions = revision.Questions.ToDictionary(q => q.Id);
        foreach (var answer in answers)
            Check(questions.TryGetValue(answer.QuestionId, out var q) && q.Options.Any(o => o.Id == answer.OptionId), "Câu hỏi hoặc lựa chọn không thuộc phiên bản được giao.");
        return answers.OrderBy(a => a.QuestionId).ToList();
    }
    public async Task<object> SaveQuizDraft(ClaimsPrincipal user, int id, TrainingQuizDraftInput input)
    {
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Learner"); var a = await LockAssignment(id); Owned(actor, a);
        Check(a.DraftEpoch == input.ExpectedDraftEpoch && a.DraftVersion == input.ExpectedDraftVersion, "Bản trả lời đã đổi hoặc đã nộp. Hãy tải lại trước khi lưu.", 409);
        await QuizMutable(a);
        var revision = await RevisionGraph().SingleAsync(r => r.Id == a.RevisionId);
        var answers = ValidateAnswers(input.Answers, revision, false);
        var existing = await _db.TrainingQuizDraftAnswers.Where(d => d.AssignmentId == id).ToListAsync();
        var now = DateTime.UtcNow;
        var incoming = answers.ToDictionary(x => x.QuestionId, x => x.OptionId);
        foreach (var draft in existing)
        {
            if (!incoming.TryGetValue(draft.QuestionId, out var selected)) _db.TrainingQuizDraftAnswers.Remove(draft);
            else { draft.SelectedOptionId = selected; draft.UpdatedAt = now; incoming.Remove(draft.QuestionId); }
        }
        _db.TrainingQuizDraftAnswers.AddRange(incoming.Select(x => new TrainingQuizDraftAnswer { AssignmentId = id, RevisionId = revision.Id, QuestionId = x.Key, SelectedOptionId = x.Value, UpdatedAt = now }));
        a.DraftVersion = checked(a.DraftVersion + 1); a.StartedAt ??= now; a.LastActivityAt = now;
        if (!a.QuizStartedAt.HasValue || await _db.TrainingQuizAttempts.AnyAsync(t => t.AssignmentId == id && t.SubmittedAt >= a.QuizStartedAt)) a.QuizStartedAt = now;
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return new { a.DraftEpoch, a.DraftVersion, AnsweredCount = answers.Count, SavedAt = now };
    }
    public async Task<object> Submit(ClaimsPrincipal user, int id, TrainingSubmitInput input)
    {
        Key(input.RequestKey);
        Check(input.Answers != null && input.Answers.All(x => x != null), "Danh sách câu trả lời không hợp lệ.");
        var hash = Hash(new { AssignmentId = id, input.ExpectedDraftEpoch, Answers = input.Answers!.OrderBy(x => x.QuestionId).Select(x => new { x.QuestionId, x.OptionId }) });
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Learner"); var a = await LockAssignment(id); Owned(actor, a);
        var previous = await _db.TrainingQuizAttempts.Include(t => t.Answers).SingleOrDefaultAsync(t => t.AssignmentId == id && t.RequestKey == input.RequestKey);
        if (previous != null)
        {
            Check(previous.RequestHash == hash, "RequestKey đã dùng với bài nộp khác.", 409);
            var previousRevision = await RevisionGraph().AsNoTracking().SingleAsync(r => r.Id == a.RevisionId);
            return AttemptOutput(previous, previousRevision, false, true);
        }
        Check(a.DraftEpoch == input.ExpectedDraftEpoch, "Lượt nháp đã đổi hoặc đã được nộp từ tab khác.", 409);
        await QuizMutable(a);
        var revision = await RevisionGraph().SingleAsync(r => r.Id == a.RevisionId);
        var answers = ValidateAnswers(input.Answers, revision, true);
        var correct = revision.Questions.ToDictionary(q => q.Id, q => q.Options.Single(o => o.IsCorrect).Id);
        var now = DateTime.UtcNow;
        var attempt = new TrainingQuizAttempt { AssignmentId = id, RevisionId = revision.Id, SubmittedDraftEpoch = a.DraftEpoch,
            RequestKey = input.RequestKey, RequestHash = hash, SubmittedAt = now, CorrectCount = answers.Count(x => correct[x.QuestionId] == x.OptionId),
            QuestionCount = revision.Questions.Count, PassPercent = revision.PassPercent!.Value,
            Answers = answers.Select(x => new TrainingQuizAttemptAnswer { RevisionId = revision.Id, QuestionId = x.QuestionId, SelectedOptionId = x.OptionId, IsCorrect = correct[x.QuestionId] == x.OptionId }).ToList() };
        attempt.IsPassed = (long)attempt.CorrectCount * 100 >= (long)attempt.PassPercent * attempt.QuestionCount;
        _db.TrainingQuizAttempts.Add(attempt);
        var drafts = await _db.TrainingQuizDraftAnswers.Where(d => d.AssignmentId == id).ToListAsync();
        _db.TrainingQuizDraftAnswers.RemoveRange(drafts);
        a.DraftEpoch = checked(a.DraftEpoch + 1); a.DraftVersion = 0; a.StartedAt ??= now; a.QuizStartedAt ??= now; a.LastActivityAt = now;
        if (attempt.IsPassed) { a.CompletedAt = now; a.CompletionDueAtUtc = a.EffectiveDueAtUtc; a.WasLate = a.EffectiveDueAtUtc.HasValue && now > a.EffectiveDueAtUtc.Value; }
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return AttemptOutput(attempt, revision, false, true);
    }
    private static object AttemptOutput(TrainingQuizAttempt t, TrainingCourseRevision revision, bool admin, bool withEpoch = false)
    {
        var explanation = revision.FeedbackPolicy == "ExplanationAfterSubmit"
            ? revision.Questions.OrderBy(q => q.SortOrder).Select(q => new { QuestionId = q.Id, q.Explanation }).ToArray() : null;
        if (admin)
            return new { t.Id, SubmittedAt = Utc(t.SubmittedAt), t.CorrectCount, t.QuestionCount, t.PassPercent, t.IsPassed,
                ScorePercent = Math.Round(t.CorrectCount * 100d / t.QuestionCount, 2),
                Answers = t.Answers.OrderBy(a => a.QuestionId).Select(a => new { a.QuestionId, a.SelectedOptionId, a.IsCorrect,
                    CorrectOptionId = revision.Questions.Single(q => q.Id == a.QuestionId).Options.Single(o => o.IsCorrect).Id }) };
        if (withEpoch)
            return new { t.Id, SubmittedAt = Utc(t.SubmittedAt), t.CorrectCount, t.QuestionCount, t.PassPercent, t.IsPassed,
                ScorePercent = Math.Round(t.CorrectCount * 100d / t.QuestionCount, 2), Explanations = explanation,
                DraftEpoch = t.SubmittedDraftEpoch + 1, DraftVersion = 0 };
        return new { t.Id, SubmittedAt = Utc(t.SubmittedAt), t.CorrectCount, t.QuestionCount, t.PassPercent, t.IsPassed,
            ScorePercent = Math.Round(t.CorrectCount * 100d / t.QuestionCount, 2), Explanations = explanation };
    }
    public async Task<object> AdjustAssignment(ClaimsPrincipal user, int id, TrainingAdjustmentInput input)
    {
        Key(input.RequestKey);
        var reason = RequiredText(input.Reason, 2000, "Lý do");
        Check(input.Kind is "GrantAttempts" or "ExtendDeadline", "Loại điều chỉnh không hợp lệ.");
        var hash = Hash(new { AssignmentId = id, input.Kind, input.ExtraAttempts, NewDueAtUtc = input.NewDueAtUtc?.UtcDateTime, Reason = reason });
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Admin"); var a = await LockAssignment(id);
        var previous = await _db.TrainingAssignmentAdjustments.SingleOrDefaultAsync(x => x.AssignmentId == id && x.RequestKey == input.RequestKey);
        if (previous != null) { Check(previous.RequestHash == hash, "RequestKey đã dùng với điều chỉnh khác.", 409); return Receipt(previous.ReceiptJson); }
        Check(a.Revision.State == "Published", "Chỉ điều chỉnh khóa đang phát hành.", 409);
        if (input.Kind == "GrantAttempts")
        {
            Check(a.Revision.CompletionMode == "Quiz", "Chỉ cấp lượt cho chương trình trắc nghiệm.");
            Check(a.CompletedAt == null, "Khóa đã đạt, không cần cấp thêm lượt.", 409);
            Check(a.Revision.MaxAttempts.HasValue, "Khóa đã không giới hạn lượt.", 409);
            Check(input.ExtraAttempts is > 0 && input.NewDueAtUtc == null, "Cấp thêm lượt cần số dương, không kèm hạn mới.");
            var cap = await EffectiveCap(a);
            Check((long)cap!.Value + input.ExtraAttempts.Value <= int.MaxValue, "Giới hạn lượt vượt phạm vi dữ liệu.");
        }
        else
        {
            Check(a.EffectiveDueAtUtc.HasValue && input.NewDueAtUtc.HasValue && input.NewDueAtUtc.Value.UtcDateTime > a.EffectiveDueAtUtc && input.ExtraAttempts == null,
                "Chỉ gia hạn một hạn cũ hữu hạn và hạn mới phải lớn hơn hạn hiện tại.");
        }
        var adjustment = new TrainingAssignmentAdjustment { AssignmentId = id, Kind = input.Kind, ExtraAttempts = input.ExtraAttempts,
            OldDueAtUtc = input.Kind == "ExtendDeadline" ? a.EffectiveDueAtUtc : null, NewDueAtUtc = input.NewDueAtUtc?.UtcDateTime,
            Reason = reason, ActorUserId = actor.UserId, RequestKey = input.RequestKey, RequestHash = hash, CreatedAt = DateTime.UtcNow, ReceiptJson = "{}" };
        if (input.Kind == "ExtendDeadline") a.EffectiveDueAtUtc = adjustment.NewDueAtUtc;
        _db.TrainingAssignmentAdjustments.Add(adjustment); await _db.SaveChangesAsync();
        var receipt = new { adjustment.Id, adjustment.Kind, adjustment.ExtraAttempts, adjustment.NewDueAtUtc, adjustment.CreatedAt };
        adjustment.ReceiptJson = System.Text.Json.JsonSerializer.Serialize(receipt, Json);
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return receipt;
    }
}
