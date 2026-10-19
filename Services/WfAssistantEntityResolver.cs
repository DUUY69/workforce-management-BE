using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

public sealed class WfAssistantEntityResolver
{
    private readonly AppDbContext _db;

    public WfAssistantEntityResolver(AppDbContext db) => _db = db;

    public sealed class ResolveResult
    {
        public Store? BestStore { get; init; }
        public Employee? BestEmployee { get; init; }
        public bool HasAmbiguity { get; init; }
        public List<string> ClarificationOptions { get; init; } = [];
        public string? ClarificationPrompt { get; init; }
        public double Confidence { get; init; } = 1;
    }

    public async Task<ResolveResult> ResolveAsync(string? message, string? sessionStoreName = null)
    {
        var result = new ResolveResult();
        if (string.IsNullOrWhiteSpace(message)) return result;

        var q = WfAssistantText.Normalize(message);
        var stores = await _db.Stores.AsNoTracking().Where(s => s.IsActive).ToListAsync();

        Store? store = null;
        if (!string.IsNullOrWhiteSpace(sessionStoreName))
            store = stores.FirstOrDefault(s => WfAssistantText.Normalize(s.Name).Contains(WfAssistantText.Normalize(sessionStoreName), StringComparison.Ordinal));

        var storeHits = stores
            .Select(s => new { Store = s, Score = ScoreName(q, s.Name, s.Brand, s.Area) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(5)
            .ToList();

        if (store == null && storeHits.Count == 1)
            store = storeHits[0].Store;
        else if (store == null && storeHits.Count > 1 && storeHits[0].Score > storeHits[1].Score + 3)
            store = storeHits[0].Store;
        else if (store == null && storeHits.Count > 1)
        {
            return new ResolveResult
            {
                HasAmbiguity = true,
                ClarificationPrompt = "Anh/chị muốn xem cửa hàng nào?",
                ClarificationOptions = storeHits.Take(4).Select(x => $"CH: {x.Store.Name}").ToList(),
                Confidence = 0.45,
            };
        }

        var employees = await _db.Employees.AsNoTracking().Where(e => e.IsActive).ToListAsync();
        var empHits = WfAssistantText.ShouldSkipEmployeeResolve(q)
            ? []
            : employees
            .Select(e => new { Emp = e, Score = ScoreName(q, e.FullName, e.EmployeeCode) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(5)
            .ToList();

        Employee? employee = null;
        if (empHits.Count == 1)
            employee = empHits[0].Emp;
        else if (empHits.Count > 1 && empHits[0].Score > empHits[1].Score + 3)
            employee = empHits[0].Emp;
        else if (empHits.Count > 1 && !result.HasAmbiguity)
        {
            return new ResolveResult
            {
                HasAmbiguity = true,
                ClarificationPrompt = "Anh/chị muốn tra nhân viên nào?",
                ClarificationOptions = empHits.Take(4).Select(x => $"NV: {x.Emp.FullName}").ToList(),
                Confidence = 0.45,
            };
        }

        return new ResolveResult
        {
            BestStore = store,
            BestEmployee = employee,
            Confidence = store != null || employee != null ? 0.9 : 1,
        };
    }

    private static int ScoreName(string q, params string?[] parts)
    {
        var score = 0;
        foreach (var p in parts)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            var n = WfAssistantText.Normalize(p);
            if (n.Length < 2) continue;
            if (q.Contains(n, StringComparison.Ordinal)) score += n.Length + 5;
            else
            {
                foreach (var tok in n.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (WfAssistantText.IsEntityStopToken(tok)) continue;
                    if (tok.Length >= 3 && q.Contains(tok, StringComparison.Ordinal)) score += tok.Length;
                }
            }
        }
        return score;
    }
}
