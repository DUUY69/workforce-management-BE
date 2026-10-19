using System.Text.Json;

namespace WorkforceManagement.Api.Services;

public sealed class WfAssistantSkillCatalog
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public WfAssistantCatalogDocument Document { get; private init; } = new();
    public IReadOnlyDictionary<string, WfAssistantSkillEntry> ById { get; private init; }
        = new Dictionary<string, WfAssistantSkillEntry>(StringComparer.OrdinalIgnoreCase);

    public static WfAssistantSkillCatalog Load(IWebHostEnvironment env)
    {
        var path = Path.Combine(env.ContentRootPath, "Assistant", "skills.json");
        if (!File.Exists(path))
            throw new FileNotFoundException("Missing Assistant/skills.json", path);

        var doc = JsonSerializer.Deserialize<WfAssistantCatalogDocument>(File.ReadAllText(path), JsonOpts)
            ?? new WfAssistantCatalogDocument();

        var map = doc.Skills
            .Where(s => !string.IsNullOrWhiteSpace(s.Id))
            .GroupBy(s => s.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        return new WfAssistantSkillCatalog { Document = doc, ById = map };
    }

    public WfAssistantSkillEntry? TryGet(string id) =>
        ById.TryGetValue(id, out var s) ? s : null;

    public WfAssistantSkillMatch? MatchMessage(string? message, string? role = null, bool onlyImplemented = false)
    {
        if (string.IsNullOrWhiteSpace(message)) return null;
        var q = WfAssistantText.Normalize(message);
        if (q.Length < 2) return null;

        WfAssistantSkillEntry? best = null;
        var bestScore = 0;
        string? bestExample = null;

        foreach (var skill in Document.Skills)
        {
            if (onlyImplemented && !WfAssistantImplementedHandlers.IsImplemented(skill.Handler ?? skill.Id)) continue;

            if (role != null && skill.Roles is { Count: > 0 }
                && !string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase)
                && !skill.Roles.Contains(role, StringComparer.OrdinalIgnoreCase))
                continue;

            foreach (var ex in skill.Examples ?? [])
            {
                var ne = WfAssistantText.Normalize(ex);
                if (ne.Length < 2) continue;
                var score = 0;
                if (string.Equals(q, ne, StringComparison.Ordinal))
                    score = 200 + ne.Length;
                else if (q.Contains(ne, StringComparison.Ordinal))
                    score = ne.Length + 10;
                else if (ne.Contains(q, StringComparison.Ordinal))
                    score = q.Length + 10 + (q.Length >= 8 ? 5 : 0);

                if (score > 0 && string.Equals(skill.Priority, "P0", StringComparison.OrdinalIgnoreCase))
                    score += 8;

                if (score > bestScore) { bestScore = score; best = skill; bestExample = ex; }
            }

            var desc = WfAssistantText.Normalize(skill.Description ?? "");
            var name = WfAssistantText.Normalize(skill.Name ?? "");
            var tokens = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var hit = tokens.Count(t => t.Length >= 2 && (desc.Contains(t, StringComparison.Ordinal) || name.Contains(t, StringComparison.Ordinal)));
            if (hit > 0)
            {
                var score = hit * 3;
                if (string.Equals(skill.Priority, "P0", StringComparison.OrdinalIgnoreCase)) score += 4;
                if (score > bestScore) { bestScore = score; best = skill; bestExample = null; }
            }
        }

        if (best == null || bestScore < 3) return null;
        return new WfAssistantSkillMatch(best, bestScore, bestExample);
    }

    public List<string> SuggestRelated(string? excludeSkillId, int take = 4)
    {
        return Document.Skills
            .Where(s => s.Id != excludeSkillId && WfAssistantImplementedHandlers.IsImplemented(s.Handler ?? s.Id))
            .Where(s => string.Equals(s.Priority, "P0", StringComparison.OrdinalIgnoreCase))
            .SelectMany(s => (s.Examples ?? []).Take(1))
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Distinct()
            .Take(take)
            .ToList();
    }
}
