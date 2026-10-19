namespace WorkforceManagement.Api.Services;

public sealed class WfAssistantOpenAiOptions
{
    public const string SectionName = "Assistant:OpenAi";

    public bool Enabled { get; set; }
    public bool LiteMode { get; set; } = true;
    public string ApiKey { get; set; } = "";
    public string Provider { get; set; } = "openrouter";
    public string Model { get; set; } = "openai/gpt-oss-120b:free";
    public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1";
    public string HttpReferer { get; set; } = "https://chamcong.unigroups.vn";
    public string SiteTitle { get; set; } = "Passion Cafe Chamcong Assistant";
    public bool UseForPlanning { get; set; } = true;
    public bool UseForResponseFormat { get; set; }
    public bool UseForIntentSummary { get; set; }
    public bool UseForGeneralChat { get; set; } = true;
    public int MaxTokens { get; set; } = 400;
    public double Temperature { get; set; } = 0.2;
}
