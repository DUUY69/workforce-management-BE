using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models.Training;

namespace WorkforceManagement.Api.Services;

public partial class TrainingService
{
    private async Task ApplyContent(TrainingCourseRevision r, TrainingContentDraftInput input)
    {
        Check(input.CompletionMode is "Quiz" or "Acknowledgement", "Chọn cách hoàn thành chương trình.");
        Check(input.Blocks != null && input.Blocks.Count <= _limits.MaxBlocks, $"Tối đa {_limits.MaxBlocks} khối.");
        Check(input.Questions != null && input.Questions.Count <= _limits.MaxQuestions, "Số câu hỏi vượt giới hạn.");
        r.Title = OptionalText(input.Title, 200, "Tiêu đề") ?? "";
        r.Description = OptionalText(input.Description, 20000, "Giới thiệu");
        r.ContentFormat = "BlocksV4"; r.CompletionMode = input.CompletionMode; r.YouTubeVideoId = null;
        if (input.CompletionMode == "Quiz")
        {
            Check(input.PassPercent is >= 1 and <= 100, "Điểm đạt phải từ 1 đến 100%.");
            Check(input.MaxAttempts == null || input.MaxAttempts > 0, "Số lượt cần là số dương hoặc không giới hạn.");
            Check(input.FeedbackPolicy is "ScoreOnly" or "ExplanationAfterSubmit", "Chọn phản hồi sau khi nộp.");
            r.PassPercent = input.PassPercent; r.MaxAttempts = input.MaxAttempts; r.FeedbackPolicy = input.FeedbackPolicy;
        }
        else
        {
            Check(input.Questions!.Count == 0 && input.PassPercent == null && input.MaxAttempts == null && input.FeedbackPolicy == null, "Xác nhận đã đọc không kèm câu hỏi hoặc chính sách thi.");
            r.PassPercent = null; r.MaxAttempts = null; r.FeedbackPolicy = null;
        }
        r.Questions = input.Questions!.Select((q, i) =>
        {
            Check(q != null && q.Options != null && q.Options.Count <= _limits.MaxOptionsPerQuestion, "Lựa chọn không hợp lệ.");
            return new TrainingQuestion { SortOrder = i + 1, Text = OptionalText(q!.Text, _limits.MaxQuestionLength, "Câu hỏi") ?? "",
                Explanation = OptionalText(q.Explanation, _limits.MaxExplanationLength, "Giải thích"),
                Options = q.Options.Select((o,j) => { Check(o != null, "Lựa chọn không hợp lệ."); return new TrainingOption { SortOrder = j+1, Text = OptionalText(o!.Text, _limits.MaxOptionLength,"Lựa chọn") ?? "", IsCorrect = o.IsCorrect }; }).ToList() };
        }).ToList();
        var ids = input.Blocks!.Where(b => b?.Id != null).Select(b => b.Id!.Value).ToArray();
        Check(ids.All(id => id > 0) && ids.Distinct().Count() == ids.Length && ids.All(id => r.Blocks.Any(b => b.Id == id)), "ID khối không thuộc bản nháp hoặc bị lặp.");
        var assets = input.Blocks.Where(b => b != null && b.AssetId.HasValue).Select(b => b.AssetId!.Value).Distinct().ToArray();
        var media = await _db.TrainingMediaAssets.Where(a => assets.Contains(a.Id)).ToDictionaryAsync(a => a.Id);
        Check(media.Count == assets.Length, "File không tồn tại.");
        var blocks = new List<TrainingContentBlock>();
        foreach (var b in input.Blocks)
        {
            Check(b != null && b.Kind is "Heading" or "Paragraph" or "Image" or "Video", "Loại khối không hợp lệ.");
            Check(b.Kind is "Heading" or "Paragraph" || b.Text == null, "Khối ảnh/video không nhận đoạn văn.");
            Check(b.Kind is "Image" or "Video" || b.AssetId == null, "Chỉ khối ảnh/video nhận file.");
            Check(b.Kind == "Image" || string.IsNullOrEmpty(b.AltText), "Chỉ khối ảnh nhận alt.");
            if(b.AssetId.HasValue) Check(b.Kind == "Video" ? media[b.AssetId.Value].ContentType == "video/mp4" : media[b.AssetId.Value].ContentType.StartsWith("image/"), "Định dạng file không khớp loại khối.");
            Check(b.Kind != "Video" || !b.AssetId.HasValue || string.IsNullOrWhiteSpace(b.YouTubeUrl), "Chọn file video hoặc YouTube.");
            Check(b.Kind == "Video" || string.IsNullOrEmpty(b.YouTubeUrl), "Chỉ khối video nhận YouTube.");
            var block = b.Id.HasValue ? r.Blocks.Single(x => x.Id == b.Id) : new TrainingContentBlock();
            block.SortOrder = blocks.Count + 1; block.Kind = b.Kind;
            block.Text = b.Kind is "Heading" or "Paragraph" ? OptionalText(b.Text, b.Kind == "Heading" ? 160 : 10000, "Nội dung") : null;
            block.MediaAssetId = b.Kind is "Image" or "Video" ? b.AssetId : null;
            block.AltText = b.Kind == "Image" ? OptionalText(b.AltText,500,"Mô tả ảnh") : null;
            block.Caption = OptionalText(b.Caption,500,"Chú thích");
            block.YouTubeVideoId = b.Kind == "Video" && !string.IsNullOrWhiteSpace(b.YouTubeUrl) ? NormalizeYouTube(b.YouTubeUrl) : null;
            blocks.Add(block);
        }
        r.Blocks = blocks; r.ConcurrencyStamp = NewStamp();
    }
    private void ValidateContentPublish(TrainingCourseRevision r)
    {
        Check(!string.IsNullOrWhiteSpace(r.Title), "Nhập tiêu đề chương trình.");
        Check(r.Blocks.Count > 0 && r.Blocks.All(b => b.Kind switch { "Heading" or "Paragraph" => !string.IsNullOrWhiteSpace(b.Text), "Image" => b.MediaAssetId.HasValue && !string.IsNullOrWhiteSpace(b.AltText), "Video" => b.MediaAssetId.HasValue || !string.IsNullOrWhiteSpace(b.YouTubeVideoId), _ => false }), "Điền đầy đủ từng khối trước khi phát hành (ảnh cần mô tả).");
        if (r.CompletionMode == "Quiz") Check(r.Questions.Count > 0 && r.Questions.All(q => !string.IsNullOrWhiteSpace(q.Text) && q.Options.Count >= 2 && q.Options.Count(o => o.IsCorrect) == 1 && q.Options.All(o => !string.IsNullOrWhiteSpace(o.Text))), "Điền đầy đủ câu hỏi và đúng một đáp án đúng cho mỗi câu.");
        else Check(r.Questions.Count == 0, "Xác nhận đọc không kèm câu hỏi.");
    }
    public async Task<object> CreateContent(ClaimsPrincipal user, TrainingContentDraftInput input)
    {
        await using var tx = await BeginMutation(); var actor = await ResolveActor(user,"Admin");
        var revision = new TrainingCourseRevision { RevisionNumber=1, CreatedByUserId=actor.UserId };
        await ApplyContent(revision,input);
        var course = new TrainingCourse { CreatedByUserId=actor.UserId }; _db.TrainingCourses.Add(course); await _db.SaveChangesAsync();
        revision.CourseId=course.Id; _db.TrainingCourseRevisions.Add(revision); await _db.SaveChangesAsync(); await tx.CommitAsync();
        return DraftOutput(revision);
    }
    public async Task<object> UpdateContent(ClaimsPrincipal user,int id,TrainingContentDraftInput input)
    {
        await using var tx=await BeginMutation(); await ResolveActor(user,"Admin"); await LockRevision(id);
        var r=await RevisionGraph().SingleOrDefaultAsync(r=>r.Id==id); if(r==null) throw Error(404,"Không tìm thấy chương trình.");
        Check(r.State=="Draft" && r.ConcurrencyStamp==input.ConcurrencyStamp,"Bản nháp đã đổi hoặc đã phát hành. Hãy tải lại.",409);
        var oldBlocks=r.Blocks.ToList(); var oldQuestions=r.Questions.ToList();
        // Move orders to a disjoint positive range before reorder (unique revision/order).
        foreach(var b in oldBlocks) b.SortOrder+=100000;
        await _db.SaveChangesAsync();
        await ApplyContent(r,input);
        _db.TrainingOptions.RemoveRange(oldQuestions.SelectMany(q=>q.Options)); _db.TrainingQuestions.RemoveRange(oldQuestions);
        _db.TrainingContentBlocks.RemoveRange(oldBlocks.Where(b=>!r.Blocks.Contains(b)));
        // Delete old questions before inserting the replacement unique ordered graph.
        var questions=r.Questions; r.Questions=new List<TrainingQuestion>(); await _db.SaveChangesAsync();
        r.Questions=questions; await _db.SaveChangesAsync(); await tx.CommitAsync(); return DraftOutput(r);
    }
    public async Task<object> CloneContent(ClaimsPrincipal user,int id)
    {
        await using var tx=await BeginMutation(); var actor=await ResolveActor(user,"Admin");
        var source=await RevisionGraph().AsNoTracking().SingleOrDefaultAsync(r=>r.Id==id); if(source==null) throw Error(404,"Không tìm thấy phiên bản.");
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT [Id] FROM [TrainingCourses] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={source.CourseId}");
        Check(source.State!="Draft" && !await Revisions.AnyAsync(r=>r.CourseId==source.CourseId && r.State=="Draft"),"Khóa đã có bản nháp.",409);
        var draft=new TrainingCourseRevision { CourseId=source.CourseId, RevisionNumber=checked(await Revisions.Where(r=>r.CourseId==source.CourseId).MaxAsync(r=>r.RevisionNumber)+1), CreatedByUserId=actor.UserId, ContentFormat="BlocksV4", CompletionMode=source.CompletionMode, Title=source.Title, Description=source.Description, PassPercent=source.PassPercent, MaxAttempts=source.MaxAttempts, FeedbackPolicy=source.FeedbackPolicy };
        draft.Questions=source.Questions.Select(q=>new TrainingQuestion { SortOrder=q.SortOrder, Text=q.Text, Explanation=q.Explanation, Options=q.Options.Select(o=>new TrainingOption { SortOrder=o.SortOrder, Text=o.Text, IsCorrect=o.IsCorrect }).ToList() }).ToList();
        if(source.ContentFormat=="LegacyV3")
        {
            // Preserve the full legacy introduction (up to20k) without narrowing it to a10k paragraph.
            draft.Description=source.Description;
            draft.Blocks.Add(new TrainingContentBlock { SortOrder=draft.Blocks.Count+1,Kind="Video",YouTubeVideoId=source.YouTubeVideoId });
        }
        else draft.Blocks=source.Blocks.Select(b=>new TrainingContentBlock { SortOrder=b.SortOrder,Kind=b.Kind,Text=b.Text,MediaAssetId=b.MediaAssetId,AltText=b.AltText,Caption=b.Caption,YouTubeVideoId=b.YouTubeVideoId }).ToList();
        _db.TrainingCourseRevisions.Add(draft); await _db.SaveChangesAsync(); await tx.CommitAsync(); return DraftOutput(draft);
    }
    private static object[] ContentOutput(TrainingCourseRevision r)
    {
        if(r.ContentFormat=="LegacyV3")
        {
            var items=new List<object>();
            if(!string.IsNullOrWhiteSpace(r.Description)) items.Add(new { Id=(int?)null, Key="legacy-description",Kind="Paragraph",Text=r.Description });
            items.Add(new { Id=(int?)null,Key="legacy-video",Kind="Video",r.YouTubeVideoId,YouTubeUrl=$"https://www.youtube.com/watch?v={r.YouTubeVideoId}" }); return items.ToArray();
        }
        return r.Blocks.OrderBy(b=>b.SortOrder).Select(b=>(object)new { b.Id,Key=b.Id.ToString(),b.SortOrder,b.Kind,b.Text,AssetId=b.MediaAssetId,b.AltText,b.Caption,b.YouTubeVideoId,YouTubeUrl=b.YouTubeVideoId==null?null:$"https://www.youtube.com/watch?v={b.YouTubeVideoId}" }).ToArray();
    }
    public async Task<object> Acknowledge(ClaimsPrincipal user,int id,TrainingAcknowledgementInput input)
    {
        Key(input.RequestKey); var hash=Hash(new { AssignmentId=id,input.ExpectedRevisionId });
        await using var tx=await BeginMutation(); var actor=await ResolveActor(user,"Learner"); var a=await LockAssignment(id); Owned(actor,a);
        if(a.AcknowledgementRequestKey==input.RequestKey) { Check(a.AcknowledgementRequestHash==hash,"RequestKey đã dùng với nội dung khác.",409); return Receipt(a.AcknowledgementReceiptJson!); }
        Check(a.RevisionId==input.ExpectedRevisionId,"Phiên bản không khớp.",409); Check(a.Revision.CompletionMode=="Acknowledgement","Chương trình này cần làm trắc nghiệm."); Mutable(a); Check(a.CompletedAt==null,"Đã xác nhận đọc.",409);
        var now=DateTime.UtcNow; a.StartedAt??=now;a.LastActivityAt=now;a.CompletedAt=now;a.AcknowledgedAt=now;a.AcknowledgedByUserId=actor.UserId;
        a.CompletionDueAtUtc=a.EffectiveDueAtUtc;a.WasLate=a.EffectiveDueAtUtc.HasValue && now>a.EffectiveDueAtUtc;
        var receipt=new { AssignmentId=id,a.RevisionId,AcknowledgedAt=Utc(now),CompletedAt=Utc(now),CompletionOutcome="Acknowledged",a.WasLate };
        a.AcknowledgementRequestKey=input.RequestKey;a.AcknowledgementRequestHash=hash;a.AcknowledgementReceiptJson=System.Text.Json.JsonSerializer.Serialize(receipt,Json);
        await _db.SaveChangesAsync();await tx.CommitAsync();return receipt;
    }
    public async Task<object> BlockVideo(ClaimsPrincipal user,int id,int blockId,TrainingVideoProgressInput? input)
    {
        await using var tx=await BeginMutation();var actor=await ResolveActor(user,"Learner");var a=await LockAssignment(id);Owned(actor,a);Mutable(a);
        Check(await _db.TrainingContentBlocks.AnyAsync(b=>b.Id==blockId && b.RevisionId==a.RevisionId && b.Kind=="Video"),"Video không thuộc chương trình.",404);
        var p=await _db.TrainingVideoProgress.SingleOrDefaultAsync(p=>p.AssignmentId==id && p.BlockId==blockId);
        if(input==null)
        {
            if(p==null){p=new TrainingVideoProgress { AssignmentId=id,RevisionId=a.RevisionId,BlockId=blockId };_db.TrainingVideoProgress.Add(p);}
            p.PlaybackSessionId=NewStamp();p.LastSequence=0;
        }
        else
        {
            Check(double.IsFinite(input.PositionSeconds) && input.PositionSeconds>=0 && (!input.DurationSeconds.HasValue || double.IsFinite(input.DurationSeconds.Value) && input.DurationSeconds>0 && input.PositionSeconds<=input.DurationSeconds),"Vị trí/thời lượng không hợp lệ.");
            Check(input.State is "playing" or "paused" or "ended","Trạng thái video không hợp lệ.");
            Check(p!=null && p.PlaybackSessionId==input.SessionId && input.Sequence>p.LastSequence,"Phiên hoặc heartbeat đã cũ.",409);
            var duration=input.DurationSeconds??p!.DurationSeconds;Check(!duration.HasValue || input.PositionSeconds<=duration,"Vị trí vượt thời lượng đã ghi nhận.");
            p.LastSequence=input.Sequence;p.LastPositionSeconds=input.PositionSeconds;p.DurationSeconds=duration;if(input.State=="ended")p.EndedAt=DateTime.UtcNow;
        }
        var now=DateTime.UtcNow;p!.LastActivityAt=now;a.StartedAt??=now;a.LastActivityAt=now;await _db.SaveChangesAsync();await tx.CommitAsync();
        return new { BlockId=blockId,SessionId=p.PlaybackSessionId,Sequence=p.LastSequence,LastVideoPositionSeconds=p.LastPositionSeconds,VideoDurationSeconds=p.DurationSeconds,LastActivityAt=Utc(p.LastActivityAt),VideoEndedAt=Utc(p.EndedAt) };
    }
}
