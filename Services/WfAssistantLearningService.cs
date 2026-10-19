using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

public sealed class WfAssistantLearningService
{
    private readonly AppDbContext _db;
    private readonly ILogger<WfAssistantLearningService> _log;

    public WfAssistantLearningService(AppDbContext db, ILogger<WfAssistantLearningService> log)
    {
        _db = db;
        _log = log;
    }

    public async Task<AssistantRuntimeLesson?> FindRuntimeLessonAsync(string normalizedQuestion)
    {
        try
        {
            var lessons = await _db.AssistantRuntimeLessons.AsNoTracking()
                .Where(l => l.Active).ToListAsync();
            return lessons
                .Where(l => normalizedQuestion.Contains(WfAssistantText.Normalize(l.Pattern), StringComparison.Ordinal)
                    || WfAssistantText.Normalize(l.Pattern).Contains(normalizedQuestion, StringComparison.Ordinal))
                .OrderByDescending(l => l.Pattern.Length)
                .FirstOrDefault();
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Runtime lessons unavailable");
            return null;
        }
    }

    public async Task<long> LogExecutionAsync(int userId, string question, string? skillId, double confidence)
    {
        try
        {
            var row = new AssistantExecutionLog
            {
                UserId = userId,
                Question = question.Length > 500 ? question[..500] : question,
                QuestionNormalized = WfAssistantText.Normalize(question),
                SkillChosen = skillId,
                Confidence = confidence,
            };
            _db.AssistantExecutionLogs.Add(row);
            await _db.SaveChangesAsync();
            return row.Id;
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Execution log unavailable");
            return 0;
        }
    }

    public async Task LogConversationAsync(
        int userId, string? sessionId, string question, string answer,
        string? intent, string? skillId, double confidence, long? executionLogId)
    {
        try
        {
            _db.AssistantConversations.Add(new AssistantConversation
            {
                UserId = userId,
                SessionId = sessionId,
                Question = question.Length > 500 ? question[..500] : question,
                Answer = answer,
                Intent = intent,
                SkillId = skillId,
                Confidence = confidence,
                ExecutionLogId = executionLogId,
            });
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Conversation log unavailable");
        }
    }

    public async Task RecordFeedbackAsync(int userId, long executionLogId, bool success, string? correctSkillId, string? note)
    {
        try
        {
            var log = await _db.AssistantExecutionLogs.FirstOrDefaultAsync(l => l.Id == executionLogId && l.UserId == userId);
            if (log == null) return;

            log.Success = success;
            log.CorrectSkillId = correctSkillId;
            log.FeedbackNote = note;

            if (!success && !string.IsNullOrWhiteSpace(correctSkillId) && !string.IsNullOrWhiteSpace(log.QuestionNormalized))
            {
                _db.AssistantRuntimeLessons.Add(new AssistantRuntimeLesson
                {
                    Pattern = log.QuestionNormalized,
                    WrongSkillId = log.SkillChosen,
                    FixSkillId = correctSkillId,
                    Source = "feedback",
                    SourceExecutionLogId = executionLogId,
                });
            }

            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Feedback save failed");
        }
    }
}
