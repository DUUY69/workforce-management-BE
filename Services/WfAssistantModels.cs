using System.Security.Claims;
using System.Text.Json;

namespace WorkforceManagement.Api.Services;

internal static class WfAssistantText
{
    public static string Normalize(string text) =>
        string.Concat(text.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark))
            .ToLowerInvariant()
            .Trim();

    public static bool ContainsAny(string normalized, params string[] phrases) =>
        phrases.Any(p => normalized.Contains(p, StringComparison.Ordinal));

    public static bool IsGreeting(string q)
    {
        if (string.IsNullOrWhiteSpace(q)) return false;
        var t = q.Trim();
        if (t is "hi" or "hello" or "chao" or "xin chao") return true;
        if (t.StartsWith("xin chao ") || t.StartsWith("chao em") || t.StartsWith("chao "))
            return true;
        if (t.StartsWith("hello ") || t.StartsWith("hi "))
            return true;
        return t is "chao ban" or "chao anh" or "chao chi" or "chao em";
    }

    public static bool IsHelp(string q) =>
        ContainsAny(q, "lam gi", "giup gi", "ban co the", "huong dan", "ho tro gi", "bot lam");

    public static bool IsThanks(string q) =>
        ContainsAny(q, "cam on", "thanks", "thank you");

    public static bool IsEntityStopToken(string token) =>
        token.Length < 3 || token is "van" or "thi" or "minh" or "nguyen" or "tran" or "le" or "pham"
            or "hoang" or "nay" or "nao" or "hom" or "cho" or "cac" or "tat" or "ca" or "em" or "anh" or "chi";

    public static bool ShouldSkipEmployeeResolve(string q) =>
        ContainsAny(q, "tom tat", "van hanh", "kpi", "dashboard", "tong hop", "bao cao", "ops ",
            "cho duyet", "check in", "checkin", "cham cong", "ai tre", "thieu ca", "thieu nhan",
            "ban co the", "lam gi", "mo ", "danh sach", "bao nhieu", "camera", "khuon mat",
            "face ai", "nhan dien", "bao hiem he thong", "muc bao hiem");

    public static bool TryRewriteClarificationPick(string raw, out string rewritten)
    {
        rewritten = "";
        var s = raw.Trim();
        if (s.StartsWith("CH:", StringComparison.OrdinalIgnoreCase))
        {
            rewritten = "ca cua hang " + s[3..].Trim();
            return rewritten.Length > 6;
        }
        if (s.StartsWith("Cua hang:", StringComparison.OrdinalIgnoreCase))
        {
            var name = s.IndexOf(':') >= 0 ? s[(s.IndexOf(':') + 1)..].Trim() : s;
            rewritten = "ca cua hang " + name;
            return rewritten.Length > 6;
        }
        if (s.StartsWith("NV:", StringComparison.OrdinalIgnoreCase))
        {
            rewritten = "lich ca " + s[3..].Trim();
            return rewritten.Length > 6;
        }
        return false;
    }
}

public sealed class WfAssistantCatalogDocument
{
    public string Version { get; set; } = "1.0.0";
    public string? Description { get; set; }
    public List<WfAssistantSkillEntry> Skills { get; set; } = [];
    public JsonElement? Stats { get; set; }
}

public sealed class WfAssistantSkillEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string System { get; set; } = "chamcong";
    public List<string> Roles { get; set; } = ["Admin"];
    public string Type { get; set; } = "query";
    public string Priority { get; set; } = "P1";
    public List<string> Examples { get; set; } = [];
    public string Handler { get; set; } = "";
    public string? ActionUrl { get; set; }
    public string Api { get; set; } = "";
}

public sealed record WfAssistantSkillMatch(WfAssistantSkillEntry Skill, int Score, string? MatchedExample);

public sealed record WfAssistantUserContext
{
    public ClaimsPrincipal User { get; init; } = null!;
    public int UserId { get; init; }
    public string Role { get; init; } = "";
    public int? EmployeeId { get; init; }
    public string Message { get; init; } = "";
    public string? SessionId { get; init; }
    public string? SessionStoreMentioned { get; init; }
    public bool? ConfirmExecute { get; init; }
    public List<WfAssistantHistoryItem>? RecentHistory { get; init; }
}

public sealed class WfAssistantPlan
{
    public WfAssistantSkillEntry Skill { get; init; } = null!;
    public int Score { get; init; }
    public double Confidence { get; init; }
    public bool NeedClarification { get; init; }
    public string? ClarificationPrompt { get; init; }
    public List<string>? ClarificationOptions { get; init; }
    public int? ResolvedStoreId { get; init; }
    public string? ResolvedStoreName { get; init; }
    public int? ResolvedEmployeeId { get; init; }
    public string? ResolvedEmployeeName { get; init; }
    public bool RequiresConfirm { get; init; }
    public bool PlannedByOpenAi { get; init; }
}

public sealed class WfAssistantExecutionContext
{
    public WfAssistantUserContext UserCtx { get; init; } = null!;
    public WfAssistantSkillEntry Skill { get; init; } = null!;
    public string Message { get; init; } = "";
    public int? StoreId { get; init; }
    public string? StoreName { get; init; }
    public int? EmployeeId { get; init; }
    public string? EmployeeName { get; init; }
}

public sealed class WfAssistantExecutionResult
{
    public string Reply { get; set; } = "";
    public string? ActionUrl { get; set; }
    public List<WfAssistantRow>? Rows { get; set; }
    public bool HasData { get; set; }
}

public sealed class WfAssistantRow
{
    public string Title { get; set; } = "";
    public string? Subtitle { get; set; }
    public string? Link { get; set; }
}

public sealed class WfAssistantHarnessResult
{
    public bool Matched { get; set; }
    public string Reply { get; set; } = "";
    public string? Intent { get; set; }
    public string? SkillId { get; set; }
    public string? SkillName { get; set; }
    public string? ActionUrl { get; set; }
    public List<WfAssistantRow>? Rows { get; set; }
    public double Confidence { get; set; } = 1;
    public bool NeedClarification { get; set; }
    public List<string>? ClarificationOptions { get; set; }
    public bool RequiresConfirm { get; set; }
    public bool PendingConfirm { get; set; }
    public string? ResolvedStoreName { get; set; }
    public List<string>? Suggestions { get; set; }
    public long? ExecutionLogId { get; set; }
    public bool UsedOpenAi { get; set; }
}

public sealed class WfAssistantChatRequest
{
    public string? Message { get; set; }
    public string? System { get; set; }
    public string? SessionId { get; set; }
    public string? SessionStoreMentioned { get; set; }
    public bool? ConfirmExecute { get; set; }
    public List<WfAssistantHistoryItem>? RecentHistory { get; set; }
}

public sealed class WfAssistantHistoryItem
{
    public string Role { get; set; } = "";
    public string Text { get; set; } = "";
    public string? SkillId { get; set; }
}

public sealed class WfAssistantFeedbackRequest
{
    public long ExecutionLogId { get; set; }
    public bool Success { get; set; }
    public string? CorrectSkillId { get; set; }
    public string? Note { get; set; }
}

public sealed class WfAssistantDismissAlertRequest
{
    public string Key { get; set; } = "";
}

public sealed class WfAssistantAlertItem
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Message { get; set; }
    public string Severity { get; set; } = "info";
    public string? ActionUrl { get; set; }
    public string? SuggestedChat { get; set; }
}
