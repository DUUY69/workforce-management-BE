namespace WorkforceManagement.Api.Services;



public sealed class WfAssistantPlanner

{

    private readonly WfAssistantSkillCatalog _catalog;

    private readonly WfAssistantEntityResolver _entities;

    private readonly WfAssistantLearningService _learning;

    private readonly WfAssistantOpenAiService _openAi;



    public WfAssistantPlanner(

        WfAssistantSkillCatalog catalog,

        WfAssistantEntityResolver entities,

        WfAssistantLearningService learning,

        WfAssistantOpenAiService openAi)

    {

        _catalog = catalog;

        _entities = entities;

        _learning = learning;

        _openAi = openAi;

    }



    public async Task<WfAssistantPlan?> PlanAsync(WfAssistantUserContext ctx)

    {

        var message = ctx.Message?.Trim() ?? "";

        if (WfAssistantText.TryRewriteClarificationPick(message, out var rewritten))

            message = rewritten;



        var q = WfAssistantText.Normalize(message);

        if (q.Length < 2) return null;



        var lesson = await _learning.FindRuntimeLessonAsync(q);

        if (lesson != null)

        {

            var skill = _catalog.TryGet(lesson.FixSkillId ?? "");

            if (skill != null && WfAssistantImplementedHandlers.IsImplemented(skill.Handler ?? skill.Id))

            {

                var entityRes = await _entities.ResolveAsync(message, ctx.SessionStoreMentioned);

                return BuildPlan(skill, 100, entityRes, ctx.ConfirmExecute == true);

            }

        }



        var entityRes2 = await _entities.ResolveAsync(message, ctx.SessionStoreMentioned);

        if (entityRes2.HasAmbiguity && ctx.ConfirmExecute != true)

        {

            return new WfAssistantPlan

            {

                Skill = _catalog.TryGet("help_capabilities") ?? new WfAssistantSkillEntry(),

                Score = 0,

                Confidence = entityRes2.Confidence,

                NeedClarification = true,

                ClarificationPrompt = entityRes2.ClarificationPrompt,

                ClarificationOptions = entityRes2.ClarificationOptions,

            };

        }



        var match = _catalog.MatchMessage(message, ctx.Role, onlyImplemented: true);



        if (_openAi.ShouldTryPlanning(match))

        {

            var (aiPlan, _) = await _openAi.TryPlanAsync(ctx with { Message = message }, entityRes2);

            if (aiPlan != null) return aiPlan;

        }



        if (match == null)

        {

            match = _catalog.MatchMessage(message, ctx.Role, onlyImplemented: false);

            if (match == null) return null;

            if (!WfAssistantImplementedHandlers.IsImplemented(match.Skill.Handler ?? match.Skill.Id))

            {

                var fallback = _catalog.TryGet("help_capabilities");

                if (fallback != null)

                    match = new WfAssistantSkillMatch(fallback, 5, null);

            }

        }



        return BuildPlan(match.Skill, match.Score, entityRes2, ctx.ConfirmExecute == true);

    }



    private static WfAssistantPlan BuildPlan(

        WfAssistantSkillEntry skill,

        int score,

        WfAssistantEntityResolver.ResolveResult entityRes,

        bool confirmed)

    {

        var confidence = Math.Min(1.0, score / 60.0);

        if (entityRes.BestStore != null) confidence = Math.Min(1.0, confidence + 0.05);

        var requiresConfirm = !confirmed && confidence < 0.55 && string.Equals(skill.Priority, "P1", StringComparison.OrdinalIgnoreCase);



        return new WfAssistantPlan

        {

            Skill = skill,

            Score = score,

            Confidence = confidence,

            ResolvedStoreId = entityRes.BestStore?.Id,

            ResolvedStoreName = entityRes.BestStore?.Name,

            ResolvedEmployeeId = entityRes.BestEmployee?.Id,

            ResolvedEmployeeName = entityRes.BestEmployee?.FullName,

            RequiresConfirm = requiresConfirm,

        };

    }

}

