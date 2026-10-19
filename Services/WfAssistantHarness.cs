using System.Security.Claims;

namespace WorkforceManagement.Api.Services;

public sealed class WfAssistantHarness
{
    private static readonly HashSet<string> DestructiveSkills = new(StringComparer.OrdinalIgnoreCase)
    {
        "action_approve_shifts",
        "action_run_payroll",
    };

    private readonly WfAssistantPlanner _planner;
    private readonly WfAssistantExecutor _executor;
    private readonly WfAssistantSkillCatalog _catalog;
    private readonly WfAssistantLearningService _learning;
    private readonly WfAssistantEntityResolver _entities;
    private readonly WfAssistantOpenAiService _openAi;

    public WfAssistantHarness(
        WfAssistantPlanner planner,
        WfAssistantExecutor executor,
        WfAssistantSkillCatalog catalog,
        WfAssistantLearningService learning,
        WfAssistantEntityResolver entities,
        WfAssistantOpenAiService openAi)
    {
        _planner = planner;
        _executor = executor;
        _catalog = catalog;
        _learning = learning;
        _entities = entities;
        _openAi = openAi;
    }

    public async Task<WfAssistantHarnessResult> RunAsync(WfAssistantUserContext ctx)
    {
        if (ctx.ConfirmExecute == false)
            return SmallTalk("Dạ em hủy thao tác.", "Cancelled");

        if (ctx.ConfirmExecute == true)
        {
            var replayed = await TryExecuteConfirmedActionAsync(ctx);
            if (replayed != null) return replayed;
        }

        var message = ctx.Message?.Trim() ?? "";
        if (WfAssistantText.TryRewriteClarificationPick(message, out var rewritten))
            message = rewritten;

        var q = WfAssistantText.Normalize(message);

        if (ctx.ConfirmExecute != true)
        {
            if (WfAssistantText.IsGreeting(q))
                return SmallTalk("Em chào anh/chị! Em là Trợ lý chấm công — hỏi tự nhiên về ca, chấm công, lương nhé.", "Greeting");
            if (WfAssistantText.IsThanks(q))
                return SmallTalk("Dạ không có chi! Cần gì cứ hỏi em.", "Thanks");
            if (WfAssistantText.IsHelp(q))
                message = "bạn có thể làm gì";
        }

        var plan = await _planner.PlanAsync(ctx with { Message = message });
        if (plan == null)
        {
            var (aiReply, usedAi) = await _openAi.TryAnalyzeUnmatchedAsync(message, ctx.Role, ctx.RecentHistory);
            return new WfAssistantHarnessResult
            {
                Matched = usedAi,
                Intent = usedAi ? "GeneralChat" : "Unknown",
                Reply = aiReply ?? "Em chưa hiểu rõ. Anh/chị thử:\n• «hôm nay em chấm chưa»\n• «ai trễ hôm nay»\n• «ca chờ duyệt»\n• «bạn có thể làm gì»",
                ActionUrl = "/dashboard/home",
                Suggestions = _catalog.SuggestRelated(null),
                Confidence = usedAi ? 0.6 : 0.3,
                UsedOpenAi = usedAi,
            };
        }

        if (plan.NeedClarification)
        {
            return new WfAssistantHarnessResult
            {
                Matched = true,
                Intent = "Clarification",
                Reply = plan.ClarificationPrompt ?? "Anh/chị giúp em làm rõ nhé?",
                NeedClarification = true,
                ClarificationOptions = plan.ClarificationOptions,
                Confidence = plan.Confidence,
            };
        }

        if (plan.RequiresConfirm && ctx.ConfirmExecute == null)
        {
            return new WfAssistantHarnessResult
            {
                Matched = true,
                Intent = "IntentConfirm",
                SkillId = plan.Skill.Id,
                SkillName = plan.Skill.Name,
                Reply = $"Anh/chị muốn em tra «{plan.Skill.Name}» không?",
                RequiresConfirm = true,
                PendingConfirm = true,
                Confidence = plan.Confidence,
                Suggestions = [plan.Skill.Examples?.FirstOrDefault() ?? plan.Skill.Name],
            };
        }

        var execCtx = BuildExecCtx(ctx, plan, message);

        if (DestructiveSkills.Contains(plan.Skill.Id) && ctx.ConfirmExecute != true
            && WantsDestructiveExecute(plan.Skill.Id, message))
        {
            var preview = await _executor.GetDestructivePreviewAsync(execCtx);
            return new WfAssistantHarnessResult
            {
                Matched = true,
                Intent = "IntentConfirm",
                SkillId = plan.Skill.Id,
                SkillName = plan.Skill.Name,
                Reply = preview,
                RequiresConfirm = true,
                PendingConfirm = true,
                Confidence = plan.Confidence,
                ResolvedStoreName = plan.ResolvedStoreName,
                ActionUrl = plan.Skill.ActionUrl,
            };
        }

        return await ExecuteAndWrapAsync(ctx, plan, execCtx, message);
    }

    private async Task<WfAssistantHarnessResult?> TryExecuteConfirmedActionAsync(WfAssistantUserContext ctx)
    {
        var history = ctx.RecentHistory;
        if (history == null || history.Count == 0) return null;

        var skillId = history.LastOrDefault(h =>
            string.Equals(h.Role, "assistant", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(h.SkillId))?.SkillId;

        if (string.IsNullOrWhiteSpace(skillId) || !DestructiveSkills.Contains(skillId)) return null;

        var skill = _catalog.TryGet(skillId);
        if (skill == null || !WfAssistantImplementedHandlers.IsImplemented(skill.Handler ?? skill.Id))
            return null;

        var origMsg = history
            .Where(h => string.Equals(h.Role, "user", StringComparison.OrdinalIgnoreCase))
            .Select(h => h.Text)
            .LastOrDefault(t => !IsConfirmPhrase(t));

        if (string.IsNullOrWhiteSpace(origMsg)) return null;

        var entityRes = await _entities.ResolveAsync(origMsg, ctx.SessionStoreMentioned);
        var plan = new WfAssistantPlan
        {
            Skill = skill,
            Score = 100,
            Confidence = 1,
            ResolvedStoreId = entityRes.BestStore?.Id,
            ResolvedStoreName = entityRes.BestStore?.Name,
            ResolvedEmployeeId = entityRes.BestEmployee?.Id,
            ResolvedEmployeeName = entityRes.BestEmployee?.FullName,
        };

        var execCtx = BuildExecCtx(ctx with { ConfirmExecute = true }, plan, origMsg);
        return await ExecuteAndWrapAsync(ctx with { ConfirmExecute = true }, plan, execCtx, origMsg);
    }

    private async Task<WfAssistantHarnessResult> ExecuteAndWrapAsync(
        WfAssistantUserContext ctx,
        WfAssistantPlan plan,
        WfAssistantExecutionContext execCtx,
        string logMessage)
    {
        var result = await _executor.ExecuteAsync(execCtx);
        var executionLogId = await _learning.LogExecutionAsync(ctx.UserId, logMessage, plan.Skill.Id, plan.Confidence);
        await _learning.LogConversationAsync(
            ctx.UserId, ctx.SessionId, logMessage, result.Reply,
            "Skill", plan.Skill.Id, plan.Confidence, executionLogId > 0 ? executionLogId : null);

        return new WfAssistantHarnessResult
        {
            Matched = true,
            Intent = string.Equals(plan.Skill.Type, "action", StringComparison.OrdinalIgnoreCase) ? "Action" : "Skill",
            SkillId = plan.Skill.Id,
            SkillName = plan.Skill.Name,
            Reply = result.Reply,
            ActionUrl = result.ActionUrl ?? plan.Skill.ActionUrl,
            Rows = result.Rows,
            Confidence = plan.Confidence,
            ResolvedStoreName = plan.ResolvedStoreName,
            Suggestions = _catalog.SuggestRelated(plan.Skill.Id),
            ExecutionLogId = executionLogId > 0 ? executionLogId : null,
            UsedOpenAi = plan.PlannedByOpenAi,
        };
    }

    private static WfAssistantExecutionContext BuildExecCtx(
        WfAssistantUserContext ctx,
        WfAssistantPlan plan,
        string message) =>
        new()
        {
            UserCtx = ctx,
            Skill = plan.Skill,
            Message = message,
            StoreId = plan.ResolvedStoreId,
            StoreName = plan.ResolvedStoreName,
            EmployeeId = plan.ResolvedEmployeeId,
            EmployeeName = plan.ResolvedEmployeeName,
        };

    private static bool IsConfirmPhrase(string? text)
    {
        var q = WfAssistantText.Normalize(text ?? "");
        return q is "dung tra cuu" or "khong phai"
            || q.StartsWith("dung,") || q.StartsWith("khong phai");
    }

    private static bool WantsDestructiveExecute(string skillId, string message)
    {
        var q = WfAssistantText.Normalize(message);
        return skillId switch
        {
            "action_approve_shifts" => WfAssistantText.ContainsAny(q,
                "duyet tat ca", "duyet het", "duyet hang loat", "approve all"),
            "action_run_payroll" => WfAssistantText.ContainsAny(q,
                "tinh luong", "chay bang luong", "tao bang luong", "generate payroll"),
            _ => false,
        };
    }

    private static WfAssistantHarnessResult SmallTalk(string reply, string intent) =>
        new() { Matched = true, Intent = intent, Reply = reply, ActionUrl = "/dashboard/home", Confidence = 1 };
}
