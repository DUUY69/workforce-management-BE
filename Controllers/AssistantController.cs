using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Route("api/assistant")]
[Authorize]
public class AssistantController : ControllerBase
{
    private readonly WfAssistantHarness _harness;
    private readonly WfAssistantSkillCatalog _catalog;
    private readonly WfAssistantLearningService _learning;
    private readonly WfAssistantAlertService _alerts;
    private readonly WfAssistantAiSettingsService _aiSettings;
    private readonly WfAssistantOpenAiService _openAi;
    private readonly AppDbContext _db;

    public AssistantController(
        WfAssistantHarness harness,
        WfAssistantSkillCatalog catalog,
        WfAssistantLearningService learning,
        WfAssistantAlertService alerts,
        WfAssistantAiSettingsService aiSettings,
        WfAssistantOpenAiService openAi,
        AppDbContext db)
    {
        _harness = harness;
        _catalog = catalog;
        _learning = learning;
        _alerts = alerts;
        _aiSettings = aiSettings;
        _openAi = openAi;
        _db = db;
    }

    private int? CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0 ? id : null;

    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "";

    private int? EmployeeId =>
        int.TryParse(User.FindFirstValue("employeeId"), out var eid) && eid > 0 ? eid : null;

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] WfAssistantChatRequest req)
    {
        var userId = CurrentUserId;
        if (userId == null) return Unauthorized();

        var message = req.Message?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(message) && req.ConfirmExecute == null)
            return BadRequest(new { message = "message là bắt buộc." });

        var ctx = new WfAssistantUserContext
        {
            User = User,
            UserId = userId.Value,
            Role = Role,
            EmployeeId = EmployeeId,
            Message = message,
            SessionId = req.SessionId,
            SessionStoreMentioned = req.SessionStoreMentioned,
            ConfirmExecute = req.ConfirmExecute,
            RecentHistory = req.RecentHistory,
        };

        var result = await _harness.RunAsync(ctx);
        return Ok(new
        {
            matched = result.Matched,
            reply = result.Reply,
            intent = result.Intent,
            skillId = result.SkillId,
            skillName = result.SkillName,
            actionUrl = result.ActionUrl,
            rows = result.Rows,
            confidence = result.Confidence,
            needClarification = result.NeedClarification,
            clarificationOptions = result.ClarificationOptions,
            requiresConfirm = result.RequiresConfirm,
            pendingConfirm = result.PendingConfirm,
            resolvedStoreName = result.ResolvedStoreName,
            suggestions = result.Suggestions,
            executionLogId = result.ExecutionLogId,
            usedOpenAi = result.UsedOpenAi,
            system = "chamcong",
        });
    }

    [HttpGet("ai-settings")]
    [Authorize(Roles = "Admin")]
    public IActionResult GetAiSettings() => Ok(_aiSettings.GetForAdmin());

    [HttpPut("ai-settings")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> PutAiSettings([FromBody] WfAssistantAiSettingsDto body)
    {
        if (string.IsNullOrWhiteSpace(body.Model))
            return BadRequest(new { message = "Model không được để trống." });
        var saved = await _aiSettings.SaveAsync(body);
        return Ok(saved);
    }

    [HttpGet("proxy")]
    public async Task<IActionResult> Proxy([FromQuery] string handler, [FromQuery] string? q)
    {
        var userId = CurrentUserId;
        if (userId == null) return Unauthorized();

        var result = await _harness.RunAsync(new WfAssistantUserContext
        {
            User = User,
            UserId = userId.Value,
            Role = Role,
            EmployeeId = EmployeeId,
            Message = q ?? handler,
        });
        return Content(result.Reply ?? "Không có dữ liệu.", "text/plain; charset=utf-8");
    }

    [HttpGet("status")]
    public IActionResult Status()
    {
        var ai = _aiSettings.GetForAdmin();
        return Ok(new
        {
            system = "chamcong",
            ready = true,
            version = "2.1",
            planner = new
            {
                mode = _openAi.IsAvailable ? "rule + openrouter" : "score-based skill catalog",
                aiEnabled = ai.Enabled && !ai.LiteMode,
                aiConfigured = ai.ApiKeyConfigured,
            },
            skills = _catalog.Document.Skills.Count,
            implementedHandlers = WfAssistantImplementedHandlers.All.Count,
        });
    }

    [HttpGet("skills/catalog")]
    public IActionResult GetCatalog([FromQuery] string? priority)
    {
        var skills = _catalog.Document.Skills.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(priority))
            skills = skills.Where(s => string.Equals(s.Priority, priority, StringComparison.OrdinalIgnoreCase));
        return Ok(new
        {
            version = _catalog.Document.Version,
            description = _catalog.Document.Description,
            stats = _catalog.Document.Stats,
            skills = skills.ToList(),
        });
    }

    [HttpGet("skills/{id}")]
    public IActionResult GetSkill(string id)
    {
        var skill = _catalog.TryGet(id);
        if (skill == null) return NotFound(new { message = $"Không tìm thấy skill '{id}'." });
        return Ok(skill);
    }

    [HttpGet("skills/implemented")]
    public IActionResult ListImplemented()
    {
        var rows = _catalog.Document.Skills
            .Where(s => WfAssistantImplementedHandlers.IsImplemented(s.Handler ?? s.Id))
            .OrderBy(s => s.Priority).ThenBy(s => s.Name)
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.Type,
                s.Priority,
                handler = s.Handler ?? s.Id,
                s.ActionUrl,
                examples = (s.Examples ?? []).Take(2).ToList(),
            })
            .ToList();
        return Ok(new { count = rows.Count, skills = rows });
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> GetAlerts()
    {
        if (CurrentUserId == null) return Unauthorized();
        var list = await _alerts.GetActiveAlertsAsync(User, Role);
        return Ok(new { count = list.Count, alerts = list, system = "chamcong" });
    }

    [HttpPost("alerts/dismiss")]
    public IActionResult DismissAlert([FromBody] WfAssistantDismissAlertRequest req)
    {
        if (CurrentUserId == null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(req.Key))
            return BadRequest(new { message = "key là bắt buộc." });
        _alerts.Dismiss(CurrentUserId.Value, req.Key.Trim());
        return Ok(new { message = "Đã ẩn cảnh báo." });
    }

    [HttpPost("feedback")]
    public async Task<IActionResult> RecordFeedback([FromBody] WfAssistantFeedbackRequest req)
    {
        if (CurrentUserId == null) return Unauthorized();
        if (req.ExecutionLogId <= 0)
            return BadRequest(new { message = "executionLogId là bắt buộc." });

        await _learning.RecordFeedbackAsync(
            CurrentUserId.Value, req.ExecutionLogId, req.Success, req.CorrectSkillId, req.Note);

        return Ok(new
        {
            message = req.Success ? "Cảm ơn anh/chị đã xác nhận." : "Đã ghi feedback — lần sau em ưu tiên skill đúng.",
            learned = !req.Success && !string.IsNullOrWhiteSpace(req.CorrectSkillId),
        });
    }

    [HttpGet("conversations")]
    public async Task<IActionResult> GetConversations(
        [FromQuery] int take = 20,
        [FromQuery] string? sessionId = null,
        [FromQuery] bool thread = false)
    {
        if (CurrentUserId == null) return Unauthorized();
        take = Math.Clamp(take, 1, 100);

        try
        {
            var query = _db.AssistantConversations.AsNoTracking()
                .Where(c => c.UserId == CurrentUserId.Value);
            if (!string.IsNullOrWhiteSpace(sessionId))
                query = query.Where(c => c.SessionId == sessionId);

            if (thread)
            {
                var threadRows = await query.OrderBy(c => c.CreatedAt).Take(take)
                    .Select(c => new { c.Id, c.Question, c.Answer, c.Intent, c.SkillId, c.CreatedAt })
                    .ToListAsync();
                return Ok(new { count = threadRows.Count, items = threadRows });
            }

            var rows = await query.OrderByDescending(c => c.CreatedAt).Take(take)
                .Select(c => new
                {
                    c.Id,
                    c.Question,
                    answerPreview = c.Answer.Length > 120 ? c.Answer.Substring(0, 120) + "…" : c.Answer,
                    c.Intent,
                    c.SkillId,
                    c.Confidence,
                    c.ExecutionLogId,
                    c.CreatedAt,
                    c.SessionId,
                })
                .ToListAsync();
            return Ok(new { count = rows.Count, items = rows });
        }
        catch
        {
            return Ok(new { count = 0, items = Array.Empty<object>() });
        }
    }
}
