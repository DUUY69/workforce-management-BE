using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Training;

namespace WorkforceManagement.Api.Services;

public partial class TrainingService
{
    public async Task<object> AdminCourses(ClaimsPrincipal user, int page, int pageSize)
    {
        await ResolveActor(user, "Admin"); Page(page, pageSize);
        var query = Revisions.AsNoTracking();
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new { CourseId = r.CourseId, RevisionId = r.Id, r.RevisionNumber, r.State, r.Title, r.Description,
                r.YouTubeVideoId, r.PassPercent, r.MaxAttempts, r.FeedbackPolicy, r.ContentFormat, r.CompletionMode, r.ConcurrencyStamp, CreatedAt = Utc(r.CreatedAt), PublishedAt = Utc(r.PublishedAt),
                QuestionCount = r.Questions.Count }).ToListAsync();
        return new { items, total, page, pageSize };
    }
    public async Task<object> AdminRevision(ClaimsPrincipal user, int id)
    {
        await ResolveActor(user, "Admin");
        var revision = await RevisionGraph().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id);
        if (revision == null) throw Error(404, "Không tìm thấy phiên bản khóa.");
        return DraftOutput(revision);
    }
    public async Task<object> CreateCourse(ClaimsPrincipal user, TrainingDraftInput input)
    {
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Admin");
        var revision = new TrainingCourseRevision { RevisionNumber = 1, State = "Draft", CreatedByUserId = actor.UserId, CreatedAt = DateTime.UtcNow };
        ApplyDraft(revision, input);
        var course = new TrainingCourse { CreatedByUserId = actor.UserId, CreatedAt = revision.CreatedAt };
        _db.TrainingCourses.Add(course);
        await _db.SaveChangesAsync();
        revision.CourseId = course.Id;
        _db.TrainingCourseRevisions.Add(revision);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return DraftOutput(revision);
    }
    public async Task<object> UpdateDraft(ClaimsPrincipal user, int id, TrainingDraftInput input)
    {
        await using var tx = await BeginMutation();
        await ResolveActor(user, "Admin");
        await LockRevision(id);
        var revision = await RevisionGraph().SingleOrDefaultAsync(r => r.Id == id);
        if (revision == null) throw Error(404, "Không tìm thấy bản nháp.");
        Check(revision.State == "Draft", "Chỉ sửa trực tiếp bản nháp. Hãy sao chép phiên bản đã phát hành.", 409);
        Check(!string.IsNullOrEmpty(input.ConcurrencyStamp) && revision.ConcurrencyStamp == input.ConcurrencyStamp, "Bản nháp đã đổi. Vui lòng tải lại.", 409);
        // Validate the complete replacement before removing the previous draft graph.
        var replacement = new TrainingCourseRevision();
        ApplyDraft(replacement, input);
        _db.TrainingOptions.RemoveRange(revision.Questions.SelectMany(q => q.Options));
        _db.TrainingQuestions.RemoveRange(revision.Questions);
        await _db.SaveChangesAsync();
        revision.Title = replacement.Title; revision.Description = replacement.Description;
        revision.YouTubeVideoId = replacement.YouTubeVideoId; revision.PassPercent = replacement.PassPercent;
        revision.MaxAttempts = replacement.MaxAttempts; revision.FeedbackPolicy = replacement.FeedbackPolicy;
        revision.ConcurrencyStamp = replacement.ConcurrencyStamp; revision.Questions = replacement.Questions;
        await _db.SaveChangesAsync();
        await tx.CommitAsync();
        return DraftOutput(revision);
    }
    public async Task<object> CloneRevision(ClaimsPrincipal user, int id)
    {
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Admin");
        var courseId = await Revisions.Where(r => r.Id == id).Select(r => (int?)r.CourseId).SingleOrDefaultAsync();
        if (courseId == null) throw Error(404, "Không tìm thấy phiên bản khóa.");
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT [Id] FROM [TrainingCourses] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={courseId.Value}");
        var source = await RevisionGraph().SingleAsync(r => r.Id == id);
        Check(source.State != "Draft", "Bản hiện tại đã là bản nháp.", 409);
        Check(!await _db.TrainingCourseRevisions.AnyAsync(r => r.CourseId == source.CourseId && r.State == "Draft"), "Khóa đã có một bản nháp. Hãy mở bản nháp đó.", 409);
        var number = await Revisions.Where(r => r.CourseId == source.CourseId).MaxAsync(r => r.RevisionNumber);
        var draft = new TrainingCourseRevision { CourseId = source.CourseId, RevisionNumber = checked(number + 1), State = "Draft", Title = source.Title,
            Description = source.Description, YouTubeVideoId = source.YouTubeVideoId, PassPercent = source.PassPercent, MaxAttempts = source.MaxAttempts,
            FeedbackPolicy = source.FeedbackPolicy, CreatedAt = DateTime.UtcNow, CreatedByUserId = actor.UserId, ConcurrencyStamp = NewStamp(),
            Questions = source.Questions.Select(q => new TrainingQuestion { SortOrder = q.SortOrder, Text = q.Text, Explanation = q.Explanation,
                Options = q.Options.Select(o => new TrainingOption { SortOrder = o.SortOrder, Text = o.Text, IsCorrect = o.IsCorrect }).ToList() }).ToList() };
        _db.TrainingCourseRevisions.Add(draft);
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return DraftOutput(draft);
    }
    public async Task<object> PublishRevision(ClaimsPrincipal user, int id, TrainingPublishInput input)
    {
        Key(input.RequestKey);
        var hash = Hash(new { RevisionId = id, input.ExpectedStamp });
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Admin"); await LockRevision(id);
        var revision = await RevisionGraph().SingleOrDefaultAsync(r => r.Id == id);
        if (revision == null) throw Error(404, "Không tìm thấy phiên bản khóa.");
        if (revision.PublishRequestKey == input.RequestKey)
        {
            Check(revision.PublishRequestHash == hash, "RequestKey đã dùng với nội dung khác.", 409);
            return Receipt(revision.PublishReceiptJson!);
        }
        Check(revision.State == "Draft", "Chỉ phát hành bản nháp.", 409);
        Check(revision.ConcurrencyStamp == input.ExpectedStamp, "Bản nháp đã đổi. Vui lòng tải lại.", 409);
        if (revision.ContentFormat == "BlocksV4") ValidateContentPublish(revision);
        else Check(revision.Questions.Count is > 0 && revision.Questions.All(q => q.Options.Count >= 2 && q.Options.Count(o => o.IsCorrect) == 1), "Bộ câu hỏi chưa hợp lệ.");
        revision.State = "Published"; revision.PublishedAt = DateTime.UtcNow; revision.PublishedByUserId = actor.UserId;
        var receipt = new { RevisionId = id, revision.State, revision.PublishedAt };
        revision.PublishRequestKey = input.RequestKey; revision.PublishRequestHash = hash;
        revision.PublishReceiptJson = System.Text.Json.JsonSerializer.Serialize(receipt, Json);
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return receipt;
    }
    public async Task<object> ArchiveRevision(ClaimsPrincipal user, int id)
    {
        await using var tx = await BeginMutation();
        await ResolveActor(user, "Admin"); await LockRevision(id);
        var revision = await Revisions.SingleOrDefaultAsync(r => r.Id == id);
        if (revision == null) throw Error(404, "Không tìm thấy phiên bản khóa.");
        Check(revision.State is "Published" or "Archived", "Bản nháp chưa thể lưu trữ.", 409);
        if (revision.State != "Archived") { revision.State = "Archived"; revision.ArchivedAt = DateTime.UtcNow; await _db.SaveChangesAsync(); }
        await tx.CommitAsync();
        return new { RevisionId = id, revision.State };
    }
    private sealed record StoreSnapshot(int StoreId, string StoreName);
    private sealed record Recipient(int EmployeeId, string EmployeeCode, string EmployeeName, List<StoreSnapshot> Stores, bool AlreadyAssigned);
    private sealed record Audience(List<Recipient> Recipients, string Fingerprint);
    private static object AudienceValues(TrainingAudienceInput input) => new
    {
        input.AudienceMode, StoreIds = (input.StoreIds ?? new()).Distinct().OrderBy(x => x).ToArray(),
        EmployeeIds = (input.EmployeeIds ?? new()).Distinct().OrderBy(x => x).ToArray(),
        DueAtUtc = input.DueAtUtc?.UtcDateTime, input.LatePolicy
    };
    private async Task<Audience> ResolveAudience(int revisionId, TrainingAudienceInput input)
    {
        Check(input.AudienceMode is "AllActiveEmployees" or "Stores" or "Employees", "Phạm vi giao không hợp lệ.");
        Check(input.LatePolicy is "AllowLate" or "BlockAfterDueDate", "Chính sách quá hạn không hợp lệ.");
        Check(input.LatePolicy != "BlockAfterDueDate" || input.DueAtUtc.HasValue, "Chặn quá hạn cần có hạn hoàn thành.");
        var selectedStores = (input.StoreIds ?? new()).Distinct().OrderBy(x => x).ToList();
        var selectedEmployees = (input.EmployeeIds ?? new()).Distinct().OrderBy(x => x).ToList();
        Check(selectedStores.All(x => x > 0) && selectedEmployees.All(x => x > 0), "ID người nhận/cửa hàng không hợp lệ.");
        Check(input.AudienceMode != "Stores" || selectedStores.Count > 0, "Cần chọn ít nhất một cửa hàng.");
        Check(input.AudienceMode != "Employees" || selectedEmployees.Count > 0, "Cần chọn ít nhất một nhân viên.");
        Check(selectedEmployees.Count <= _limits.MaxAudienceSize && selectedStores.Count <= _limits.MaxAudienceSize, "Tập người nhận vượt giới hạn hệ thống.");
        var stores = await _db.Stores.AsNoTracking().Where(s => s.IsActive).Select(s => new { s.Id, s.Name, s.ManagerEmployeeId }).ToListAsync();
        if (input.AudienceMode == "Stores") Check(selectedStores.All(id => stores.Any(s => s.Id == id)), "Một số cửa hàng không tồn tại hoặc đã vô hiệu.");
        var employeeQuery = _db.Employees.AsNoTracking().Where(e => e.IsActive && e.User.IsActive && (e.User.Role == "Employee" || e.User.Role == "Manager"));
        if (input.AudienceMode == "Employees") employeeQuery = employeeQuery.Where(e => selectedEmployees.Contains(e.Id));
        var employees = await employeeQuery.Select(e => new { e.Id, e.EmployeeCode, e.FullName, e.User.Role }).ToListAsync();
        if (input.AudienceMode == "Employees") Check(employees.Count == selectedEmployees.Count, "Một số nhân viên không đủ điều kiện nhận khóa.");
        var activeIds = stores.Select(s => s.Id).ToList();
        var membership = await _db.EmployeeStores.AsNoTracking().Where(es => activeIds.Contains(es.StoreId)).Select(es => new { es.EmployeeId, es.StoreId }).ToListAsync();
        var managers = await _db.StoreManagers.AsNoTracking().Where(sm => activeIds.Contains(sm.StoreId)).Select(sm => new { sm.EmployeeId, sm.StoreId }).ToListAsync();
        var assigned = await Assignments.Where(a => a.RevisionId == revisionId).Select(a => a.EmployeeId).ToListAsync();
        var assignedIds = assigned.ToHashSet(); var recipients = new List<Recipient>();
        var storeNames = stores.ToDictionary(s => s.Id, s => s.Name);
        var memberships = membership.GroupBy(es => es.EmployeeId).ToDictionary(g => g.Key, g => g.Select(es => es.StoreId).ToHashSet());
        var managerStores = managers.GroupBy(sm => sm.EmployeeId).ToDictionary(g => g.Key, g => g.Select(sm => sm.StoreId).ToHashSet());
        foreach (var employee in employees.OrderBy(e => e.Id))
        {
            var ids = memberships.TryGetValue(employee.Id, out var values) ? new HashSet<int>(values) : new HashSet<int>();
            if (employee.Role == "Manager")
            {
                if (managerStores.TryGetValue(employee.Id, out var management)) ids.UnionWith(management);
                ids.UnionWith(stores.Where(s => s.ManagerEmployeeId == employee.Id).Select(s => s.Id));
            }
            if (input.AudienceMode == "Stores") ids.IntersectWith(selectedStores);
            if (input.AudienceMode == "Stores" && ids.Count == 0) continue;
            recipients.Add(new(employee.Id, employee.EmployeeCode, employee.FullName, ids.OrderBy(x => x).Select(id => new StoreSnapshot(id, storeNames[id])).ToList(), assignedIds.Contains(employee.Id)));
        }
        Check(recipients.Count > 0, "Không có nhân viên đủ điều kiện nhận khóa.");
        Check(recipients.Count <= _limits.MaxAudienceSize, "Tập người nhận vượt giới hạn hệ thống.");
        var revision = await Revisions.AsNoTracking().Where(r => r.Id == revisionId).Select(r => new { r.Id, r.State, r.ConcurrencyStamp }).SingleAsync();
        return new(recipients, Hash(new { revision, Input = AudienceValues(input), Recipients = recipients }));
    }
    public async Task<object> AudiencePreview(ClaimsPrincipal user, int id, TrainingAudienceInput input)
    {
        await ResolveActor(user, "Admin");
        var state = await Revisions.Where(r => r.Id == id).Select(r => r.State).SingleOrDefaultAsync();
        if (state == null) throw Error(404, "Không tìm thấy phiên bản khóa.");
        Check(state == "Published", "Chỉ giao phiên bản đã phát hành.", 409);
        var audience = await ResolveAudience(id, input);
        return new { audience.Fingerprint, TotalEligible = audience.Recipients.Count, NewCount = audience.Recipients.Count(r => !r.AlreadyAssigned),
            ExistingCount = audience.Recipients.Count(r => r.AlreadyAssigned), Items = audience.Recipients.Take(100) };
    }
    public async Task<object> Assign(ClaimsPrincipal user, int id, TrainingAssignInput input)
    {
        Key(input.RequestKey);
        var hash = Hash(new { RevisionId = id, Input = AudienceValues(input), input.Fingerprint });
        await using var tx = await BeginMutation();
        var actor = await ResolveActor(user, "Admin"); await LockRevision(id);
        var revision = await Revisions.SingleOrDefaultAsync(r => r.Id == id);
        if (revision == null) throw Error(404, "Không tìm thấy phiên bản khóa.");
        var previous = await _db.TrainingDeliveryBatches.SingleOrDefaultAsync(b => b.RevisionId == id && b.RequestKey == input.RequestKey);
        if (previous != null) { Check(previous.RequestHash == hash, "RequestKey đã dùng với nội dung khác.", 409); return Receipt(previous.ReceiptJson); }
        Check(revision.State == "Published", "Chỉ giao phiên bản đã phát hành.", 409);
        var audience = await ResolveAudience(id, input);
        Check(input.Fingerprint == audience.Fingerprint, "Tập người nhận hoặc thông tin khóa đã đổi. Hãy xem trước lại.", 409);
        var now = DateTime.UtcNow;
        var batch = new TrainingDeliveryBatch { RevisionId = id, ActorUserId = actor.UserId, RequestKey = input.RequestKey, RequestHash = hash,
            AudienceMode = input.AudienceMode, AudienceJson = System.Text.Json.JsonSerializer.Serialize(AudienceValues(input), Json), Fingerprint = audience.Fingerprint,
            DueAtUtc = input.DueAtUtc?.UtcDateTime, LatePolicy = input.LatePolicy, CreatedAt = now,
            AddedCount = audience.Recipients.Count(r => !r.AlreadyAssigned), SkippedCount = audience.Recipients.Count(r => r.AlreadyAssigned), ReceiptJson = "{}" };
        _db.TrainingDeliveryBatches.Add(batch); await _db.SaveChangesAsync();
        var assignments = audience.Recipients.Where(r => !r.AlreadyAssigned).Select(r => new TrainingCourseAssignment
        {
            RevisionId = id, EmployeeId = r.EmployeeId, FirstDeliveryBatchId = batch.Id,
            EmployeeCodeSnapshot = r.EmployeeCode, EmployeeNameSnapshot = r.EmployeeName, AssignedAt = now,
            OriginalDueAtUtc = batch.DueAtUtc, EffectiveDueAtUtc = batch.DueAtUtc, LatePolicy = batch.LatePolicy,
            DraftEpoch = 1, DraftVersion = 0,
            Stores = r.Stores.Select(s => new TrainingAssignmentStore { StoreId = s.StoreId, StoreNameSnapshot = s.StoreName }).ToList()
        }).ToList();
        _db.TrainingCourseAssignments.AddRange(assignments);
        var receipt = new { BatchId = batch.Id, RevisionId = id, batch.AddedCount, batch.SkippedCount };
        batch.ReceiptJson = System.Text.Json.JsonSerializer.Serialize(receipt, Json);
        await _db.SaveChangesAsync(); await tx.CommitAsync();
        return receipt;
    }
}
