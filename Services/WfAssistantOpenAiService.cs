using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace WorkforceManagement.Api.Services;

public sealed class WfAssistantOpenAiService
{
    private const string OpenRouterDefaultBase = "https://openrouter.ai/api/v1";
    private const string OpenAiDefaultBase = "https://api.openai.com/v1";
    private const int WeakRuleScoreThreshold = 25;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly HttpClient _http;
    private readonly IOptionsMonitor<WfAssistantOpenAiOptions> _optsMonitor;
    private readonly WfAssistantSkillCatalog _catalog;
    private readonly ILogger<WfAssistantOpenAiService> _log;

    public WfAssistantOpenAiService(
        HttpClient http,
        IOptionsMonitor<WfAssistantOpenAiOptions> opts,
        WfAssistantSkillCatalog catalog,
        ILogger<WfAssistantOpenAiService> log)
    {
        _http = http;
        _optsMonitor = opts;
        _catalog = catalog;
        _log = log;
    }

    private WfAssistantOpenAiOptions Opts => _optsMonitor.CurrentValue;

    private string? _lastLlmError;

    public string? LastLlmError => _lastLlmError;

    public bool IsConfigured => !Opts.LiteMode && Opts.Enabled;

    public bool IsAvailable =>
        IsConfigured
        && (IsOllamaProvider() || !string.IsNullOrWhiteSpace(ResolveApiKey()));

    public bool CanGeneralChat => IsAvailable && Opts.UseForGeneralChat;

    public bool ShouldTryPlanning(WfAssistantSkillMatch? ruleMatch) =>
        IsAvailable && Opts.UseForPlanning
        && (ruleMatch == null || ruleMatch.Score < WeakRuleScoreThreshold);

    public async Task<(WfAssistantPlan? Plan, bool Used)> TryPlanAsync(
        WfAssistantUserContext ctx,
        WfAssistantEntityResolver.ResolveResult entityRes)
    {
        if (!IsAvailable || !Opts.UseForPlanning) return (null, false);

        var skillLines = _catalog.Document.Skills
            .Where(s => WfAssistantImplementedHandlers.IsImplemented(s.Handler ?? s.Id))
            .OrderByDescending(s => string.Equals(s.Priority, "P0", StringComparison.OrdinalIgnoreCase))
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(s =>
            {
                var examples = (s.Examples ?? []).Take(2).ToList();
                var ex = examples.Count > 0 ? string.Join(" · ", examples) : s.Name;
                return $"- {s.Id}: {s.Name} — {ex}";
            });

        var system = """
            Bạn là Planner Agent cho trợ lý chấm công Passion Cafe (ca làm, check-in, lương, camera AI).
            Nhiệm vụ: hiểu câu hỏi tự nhiên (đồng nghĩa, lỗi chính tả, tiếng Việt không dấu) và chọn MỘT skill_id để tra cứu dữ liệu.
            Trả JSON duy nhất: {"skillId":"..."} HOẶC {"none":true}
            Optional: "storeHint" nếu user nhắc cửa hàng.
            CHỈ dùng id có trong danh sách. Không bịa số liệu. Không trả lời user trực tiếp.
            Đọc LỊCH SỬ PHIÊN nếu có — câu ngắn tiếp nối («chi tiết», «còn ai nữa») phải hiểu theo chủ đề trước đó.
            """;

        var historyBlock = ctx.RecentHistory is { Count: > 0 }
            ? $"\nLịch sử phiên:\n{FormatHistoryForPrompt(ctx.RecentHistory)}\n"
            : "";

        var user = $"""
            Role: {ctx.Role ?? "Admin"}
            CH đã resolve: {entityRes.BestStore?.Name ?? "—"}
            NV đã resolve: {entityRes.BestEmployee?.FullName ?? "—"}
            {historyBlock}
            Câu user: {ctx.Message}

            SKILLS:
            {string.Join("\n", skillLines)}
            """;

        try
        {
            var raw = await ChatAsync(system, user, jsonMode: true);
            if (string.IsNullOrWhiteSpace(raw)) return (null, false);

            var choice = JsonSerializer.Deserialize<PlannerChoice>(raw, JsonOpts);
            if (choice?.None == true) return (null, true);

            if (string.IsNullOrWhiteSpace(choice?.SkillId)) return (null, true);

            var skill = _catalog.TryGet(choice.SkillId);
            if (skill == null || !WfAssistantImplementedHandlers.IsImplemented(skill.Handler ?? skill.Id))
                return (null, true);

            return (new WfAssistantPlan
            {
                Skill = skill,
                Score = 80,
                Confidence = 0.85,
                ResolvedStoreId = entityRes.BestStore?.Id,
                ResolvedStoreName = entityRes.BestStore?.Name ?? choice.StoreHint,
                ResolvedEmployeeId = entityRes.BestEmployee?.Id,
                ResolvedEmployeeName = entityRes.BestEmployee?.FullName,
                PlannedByOpenAi = true,
            }, true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "OpenRouter planner failed");
            return (null, false);
        }
    }

    public async Task<(string? Text, bool Used)> TryAnalyzeUnmatchedAsync(
        string userMessage,
        string? role,
        IReadOnlyList<WfAssistantHistoryItem>? history = null)
    {
        if (!CanGeneralChat) return (OfflineAnalyzeHint(userMessage), false);
        if (string.IsNullOrWhiteSpace(userMessage)) return (null, false);

        var historyBlock = history is { Count: > 0 }
            ? $"\nLịch sử phiên:\n{FormatHistoryForPrompt(history)}\n"
            : "";

        var system = """
            Bạn là trợ lý chấm công Passion Cafe. Xưng "em", gọi user "anh/chị".
            Hệ thống chưa tự tra được dữ liệu cho câu này — nhiệm vụ PHÂN TÍCH câu hỏi, KHÔNG từ chối hay nói «câu không hợp lệ».
            QUY TẮC:
            - Đọc lịch sử để hiểu câu tiếp nối.
            - Nếu có thể là tra cứu hệ thống: đoán 2–3 ý, hỏi «Ý anh là … hay …?» kèm ví dụ (ca, chấm công, lương, camera…).
            - KHÔNG khẳng định «không có dữ liệu» — em chưa tra, chỉ đang làm rõ ý.
            - Câu toán / kiến thức chung: trả lời ngắn trực tiếp.
            - Không nhắc skill, SQL, API.
            - 2–5 câu, tiếng Việt, dễ đọc mobile.
            """;

        var user = $"Role: {role ?? "Admin"}{historyBlock}\nCâu user: {userMessage.Trim()}";

        try
        {
            var text = await ChatAsync(system, user, jsonMode: false);
            return string.IsNullOrWhiteSpace(text)
                ? (OfflineAnalyzeHint(userMessage, _lastLlmError), false)
                : (text.Trim(), true);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "LLM analyze unmatched failed");
            _lastLlmError = ex.Message;
            return (OfflineAnalyzeHint(userMessage, _lastLlmError), false);
        }
    }

    private static string OfflineAnalyzeHint(string message, string? llmError = null)
    {
        if (!string.IsNullOrWhiteSpace(llmError))
        {
            var shortErr = llmError.Contains("401", StringComparison.Ordinal) || llmError.Contains("User not found", StringComparison.OrdinalIgnoreCase)
                ? "API key OpenRouter không hợp lệ (401)"
                : llmError.Contains("429", StringComparison.Ordinal) || llmError.Contains("rate-limit", StringComparison.OrdinalIgnoreCase)
                    ? "Model free đang bị giới hạn tần suất (429) — thử lại sau vài phút"
                    : llmError.Length > 120 ? llmError[..120] + "…" : llmError;
            return $"Em chưa gọi được OpenRouter: {shortErr}.";
        }

        var q = WfAssistantText.Normalize(message);
        if (WfAssistantText.IsHelp(q) || q.Contains("lam gi", StringComparison.Ordinal))
        {
            return """
                Em là Trợ lý chấm công — anh/chị có thể hỏi:
                • «hôm nay em chấm chưa»
                • «ai trễ hôm nay»
                • «ca chờ duyệt»
                • «tóm tắt vận hành hôm nay»
                """;
        }

        return """
            Em chưa tra tự động được — có thể ý anh là một trong các câu sau?
            • «Hôm nay em chấm chưa»
            • «Ai trễ hôm nay»
            • «Ca chờ duyệt»
            Anh gõ lại theo một trong các kiểu trên hoặc nói rõ hơn nhé.
            """;
    }

    private static string FormatHistoryForPrompt(IReadOnlyList<WfAssistantHistoryItem> history)
    {
        var lines = history.TakeLast(8).Select(h =>
        {
            var who = string.Equals(h.Role, "user", StringComparison.OrdinalIgnoreCase) ? "User" : "Assistant";
            var skill = string.IsNullOrWhiteSpace(h.SkillId) ? "" : $" [skill:{h.SkillId}]";
            return $"{who}{skill}: {h.Text?.Trim()}";
        });
        return string.Join("\n", lines);
    }

    private async Task<string?> ChatAsync(string system, string user, bool jsonMode)
    {
        var apiKey = ResolveApiKey();
        var useOllama = IsOllamaProvider();
        if (!useOllama && string.IsNullOrWhiteSpace(apiKey)) return null;

        var body = new Dictionary<string, object>
        {
            ["model"] = Opts.Model,
            ["temperature"] = Opts.Temperature,
            ["max_tokens"] = Opts.MaxTokens,
            ["messages"] = new object[]
            {
                new { role = "system", content = system },
                new { role = "user", content = user },
            },
        };
        if (jsonMode && !useOllama)
            body["response_format"] = new { type = "json_object" };
        else if (jsonMode)
            body["format"] = "json";

        var url = $"{ResolveChatBaseUrl().TrimEnd('/')}/chat/completions";

        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        if (!string.IsNullOrWhiteSpace(apiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        if (IsOpenRouterProvider())
        {
            if (!string.IsNullOrWhiteSpace(Opts.HttpReferer))
                TryAddAsciiHeader(req, "HTTP-Referer", Opts.HttpReferer);
            if (!string.IsNullOrWhiteSpace(Opts.SiteTitle))
                TryAddAsciiHeader(req, "X-Title", Opts.SiteTitle);
        }
        req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        using var res = await _http.SendAsync(req);
        var json = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode)
        {
            _lastLlmError = $"HTTP {(int)res.StatusCode}";
            try
            {
                using var errDoc = JsonDocument.Parse(json);
                if (errDoc.RootElement.TryGetProperty("error", out var err))
                {
                    if (err.TryGetProperty("message", out var msg))
                        _lastLlmError = msg.GetString() ?? _lastLlmError;
                    if (err.TryGetProperty("code", out var code))
                        _lastLlmError = $"{_lastLlmError} ({code})";
                }
            }
            catch { /* ignore parse */ }

            _log.LogWarning("LLM HTTP {Status} ({Provider}): {Body}",
                (int)res.StatusCode, Opts.Provider, json.Length > 200 ? json[..200] : json);
            return null;
        }

        _lastLlmError = null;

        using var doc = JsonDocument.Parse(json);
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();
    }

    private static void TryAddAsciiHeader(HttpRequestMessage req, string name, string value)
    {
        var ascii = ToAsciiHeaderValue(value);
        if (string.IsNullOrWhiteSpace(ascii)) return;
        req.Headers.TryAddWithoutValidation(name, ascii);
    }

    /// <summary>HTTP headers chỉ chấp nhận ASCII — bỏ dấu tiếng Việt để tránh lỗi OpenRouter.</summary>
    private static string ToAsciiHeaderValue(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var normalized = value.Normalize(System.Text.NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)
                == System.Globalization.UnicodeCategory.NonSpacingMark)
                continue;
            if (c <= 127) sb.Append(c);
        }
        return sb.ToString().Trim();
    }

    private bool IsOllamaProvider() =>
        string.Equals(Opts.Provider, "ollama", StringComparison.OrdinalIgnoreCase);

    private bool IsOpenRouterProvider() =>
        string.Equals(Opts.Provider, "openrouter", StringComparison.OrdinalIgnoreCase);

    private string ResolveChatBaseUrl()
    {
        if (IsOllamaProvider())
            return string.IsNullOrWhiteSpace(Opts.BaseUrl) ? "http://localhost:11434/v1" : Opts.BaseUrl.Trim();
        if (IsOpenRouterProvider())
            return string.IsNullOrWhiteSpace(Opts.BaseUrl) || Opts.BaseUrl.Contains("11434", StringComparison.Ordinal)
                ? OpenRouterDefaultBase
                : Opts.BaseUrl.Trim();
        if (!string.IsNullOrWhiteSpace(Opts.BaseUrl)
            && Opts.BaseUrl.Contains("openrouter", StringComparison.OrdinalIgnoreCase))
            return Opts.BaseUrl.Trim();
        return OpenAiDefaultBase;
    }

    private string? ResolveApiKey()
    {
        if (!string.IsNullOrWhiteSpace(Opts.ApiKey))
            return WfAssistantAiSettingsService.SanitizeApiKey(Opts.ApiKey);
        if (IsOllamaProvider()) return "ollama";
        if (IsOpenRouterProvider())
        {
            var or = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
            if (!string.IsNullOrWhiteSpace(or)) return or.Trim();
        }
        var env = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        return string.IsNullOrWhiteSpace(env) ? null : env.Trim();
    }

    private sealed class PlannerChoice
    {
        public string? SkillId { get; set; }
        public string? StoreHint { get; set; }
        public bool None { get; set; }
    }
}
