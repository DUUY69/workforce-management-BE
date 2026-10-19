using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace WorkforceManagement.Api.Services;

public sealed class WfAssistantAiSettingsDto
{
    public bool LiteMode { get; set; }
    public bool Enabled { get; set; }
    public string Provider { get; set; } = "openrouter";
    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";
    public string Model { get; set; } = "openai/gpt-oss-120b:free";
    public string? ApiKey { get; set; }
    public bool UseForPlanning { get; set; } = true;
    public bool UseForResponseFormat { get; set; }
    public bool UseForIntentSummary { get; set; }
    public bool UseForGeneralChat { get; set; } = true;
    public int MaxTokens { get; set; } = 400;
    public double Temperature { get; set; } = 0.2;
    public bool ApiKeyConfigured { get; set; }
    public string? ApiKeyHint { get; set; }
}

public sealed class WfAssistantAiSettingsService
{
    public const string LocalFileName = "appsettings.Assistant.local.json";

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private readonly IWebHostEnvironment _env;
    private readonly IOptionsMonitor<WfAssistantOpenAiOptions> _opts;
    private readonly IConfiguration _config;
    private readonly ILogger<WfAssistantAiSettingsService> _log;

    public WfAssistantAiSettingsService(
        IWebHostEnvironment env,
        IOptionsMonitor<WfAssistantOpenAiOptions> opts,
        IConfiguration config,
        ILogger<WfAssistantAiSettingsService> log)
    {
        _env = env;
        _opts = opts;
        _config = config;
        _log = log;
    }

    private string LocalPath => Path.Combine(_env.ContentRootPath, LocalFileName);

    public WfAssistantAiSettingsDto GetForAdmin()
    {
        var o = _opts.CurrentValue;
        var key = ResolveEffectiveApiKey(o);
        return new WfAssistantAiSettingsDto
        {
            LiteMode = o.LiteMode,
            Enabled = o.Enabled,
            Provider = o.Provider ?? "openrouter",
            BaseUrl = o.BaseUrl ?? "",
            Model = o.Model ?? "",
            UseForPlanning = o.UseForPlanning,
            UseForResponseFormat = o.UseForResponseFormat,
            UseForIntentSummary = o.UseForIntentSummary,
            UseForGeneralChat = o.UseForGeneralChat,
            MaxTokens = o.MaxTokens,
            Temperature = o.Temperature,
            ApiKeyConfigured = !string.IsNullOrWhiteSpace(key),
            ApiKeyHint = MaskKey(key),
        };
    }

    public async Task<WfAssistantAiSettingsDto> SaveAsync(WfAssistantAiSettingsDto input)
    {
        var current = _opts.CurrentValue;
        var existingKey = ResolveEffectiveApiKey(current);
        var newKey = string.IsNullOrWhiteSpace(input.ApiKey) ? existingKey : SanitizeApiKey(input.ApiKey);

        var section = new JsonObject
        {
            ["OpenAi"] = new JsonObject
            {
                ["LiteMode"] = input.LiteMode,
                ["Enabled"] = input.Enabled,
                ["Provider"] = input.Provider?.Trim() ?? "openrouter",
                ["BaseUrl"] = input.BaseUrl?.Trim() ?? "https://openrouter.ai/api/v1",
                ["Model"] = input.Model?.Trim() ?? "openai/gpt-oss-120b:free",
                ["ApiKey"] = newKey ?? "",
                ["UseForPlanning"] = input.UseForPlanning,
                ["UseForResponseFormat"] = input.UseForResponseFormat,
                ["UseForIntentSummary"] = input.UseForIntentSummary,
                ["UseForGeneralChat"] = input.UseForGeneralChat,
                ["MaxTokens"] = input.MaxTokens,
                ["Temperature"] = input.Temperature,
            },
        };

        var root = new JsonObject { ["Assistant"] = section };
        await File.WriteAllTextAsync(LocalPath, root.ToJsonString(JsonOpts));
        _log.LogInformation("Đã lưu cấu hình AI vào {Path}", LocalFileName);

        if (_config is IConfigurationRoot cfgRoot)
            cfgRoot.Reload();

        return GetForAdmin();
    }

    private static string? ResolveEffectiveApiKey(WfAssistantOpenAiOptions o)
    {
        if (!string.IsNullOrWhiteSpace(o.ApiKey)) return SanitizeApiKey(o.ApiKey);
        if (string.Equals(o.Provider, "ollama", StringComparison.OrdinalIgnoreCase)) return "ollama";
        if (string.Equals(o.Provider, "openrouter", StringComparison.OrdinalIgnoreCase))
        {
            var or = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
            if (!string.IsNullOrWhiteSpace(or)) return or.Trim();
        }
        var openAi = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        return string.IsNullOrWhiteSpace(openAi) ? null : openAi.Trim();
    }

    private static string? MaskKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key == "ollama") return null;
        if (key.Length <= 8) return "••••";
        return $"{key[..4]}…{key[^4..]}";
    }

    /// <summary>Loại bỏ khoảng trắng và dấu ngoặc kép thừa khi copy-paste key.</summary>
    internal static string? SanitizeApiKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var k = key.Trim().Trim('"', '\'', ' ', '\t', '\r', '\n');
        return string.IsNullOrWhiteSpace(k) ? null : k;
    }
}
