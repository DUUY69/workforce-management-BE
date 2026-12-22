using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using WorkforceManagement.Api.Models;
using WorkforceManagement.Api.Models.Training;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/training/v4")]
[TypeFilter(typeof(TrainingExceptionFilter))]
public sealed class TrainingContentController : ControllerBase
{
    private readonly TrainingService _training;
    public TrainingContentController(TrainingService training) { _training=training; _training.UseV4(); }
    private IActionResult Result(object data) => Ok(ApiResponse<object>.Ok(data));
    [HttpGet("admin/courses")]
    public async Task<IActionResult> Courses([FromQuery] int page = 1, [FromQuery] int pageSize = 25) => Result(await _training.AdminCourses(User, page, pageSize));
    [HttpPost("admin/courses")]
    public async Task<IActionResult> Create([FromBody] TrainingContentDraftInput input) => Result(await _training.CreateContent(User, input));
    [HttpGet("admin/revisions/{id:int}")]
    public async Task<IActionResult> Revision(int id) => Result(await _training.AdminRevision(User, id));
    [HttpPut("admin/revisions/{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] TrainingContentDraftInput input) => Result(await _training.UpdateContent(User, id, input));
    [HttpPost("admin/revisions/{id:int}/clone")]
    public async Task<IActionResult> Clone(int id) => Result(await _training.CloneContent(User, id));
    [HttpPost("admin/revisions/{id:int}/publish")]
    public async Task<IActionResult> Publish(int id, [FromBody] TrainingPublishInput input) => Result(await _training.PublishRevision(User, id, input));
    [HttpPost("admin/revisions/{id:int}/archive")]
    public async Task<IActionResult> Archive(int id) => Result(await _training.ArchiveRevision(User, id));
    [HttpPost("admin/revisions/{id:int}/audience-preview")]
    public async Task<IActionResult> Preview(int id, [FromBody] TrainingAudienceInput input) => Result(await _training.AudiencePreview(User, id, input));
    [HttpPost("admin/revisions/{id:int}/assign")]
    public async Task<IActionResult> Assign(int id, [FromBody] TrainingAssignInput input) => Result(await _training.Assign(User, id, input));
    [HttpGet("me")]
    public async Task<IActionResult> Mine([FromQuery] int page = 1, [FromQuery] int pageSize = 25, [FromQuery] string view = "all") => Result(await _training.MyCourses(User, page, pageSize, view));
    [HttpGet("me/count")]
    public async Task<IActionResult> Count() => Result(await _training.MyCount(User));
    [HttpGet("me/{id:int}")]
    public async Task<IActionResult> Detail(int id) => Result(await _training.LearnerDetail(User, id));
    [HttpPost("me/{id:int}/opened")]
    public async Task<IActionResult> Open(int id) => Result(await _training.OpenAssignment(User, id));
    [HttpPost("me/{id:int}/legacy-video-session")]
    public async Task<IActionResult> VideoSession(int id) => Result(await _training.StartVideoSession(User, id));
    [HttpPost("me/{id:int}/legacy-video-progress")]
    public async Task<IActionResult> VideoProgress(int id, [FromBody] TrainingVideoProgressInput input) => Result(await _training.VideoProgress(User, id, input));
    [HttpPost("me/{id:int}/quiz-start")]
    public async Task<IActionResult> QuizStart(int id) => Result(await _training.StartQuiz(User, id));
    [HttpPut("me/{id:int}/quiz-draft")]
    public async Task<IActionResult> QuizDraft(int id, [FromBody] TrainingQuizDraftInput input) => Result(await _training.SaveQuizDraft(User, id, input));
    [HttpPost("me/{id:int}/attempts")]
    public async Task<IActionResult> Submit(int id, [FromBody] TrainingSubmitInput input) => Result(await _training.Submit(User, id, input));
    [HttpGet("me/{id:int}/attempts")]
    public async Task<IActionResult> Attempts(int id) => Result(await _training.MyAttempts(User, id));
    [HttpGet("reports")]
    public async Task<IActionResult> Reports([FromQuery] TrainingReportQuery input) => Result(await _training.Reports(User, input));
    [HttpGet("reports/courses")]
    public async Task<IActionResult> ReportCourses() => Result(await _training.ReportCourses(User));
    [HttpGet("reports/{revisionId:int}")]
    public async Task<IActionResult> Report(int revisionId, [FromQuery] TrainingReportQuery input) { input.RevisionId = revisionId; return Result(await _training.Reports(User, input)); }
    [HttpGet("admin/assignments/{id:int}/tracking")]
    public async Task<IActionResult> Tracking(int id) => Result(await _training.AdminTracking(User, id));
    [HttpPost("admin/assignments/{id:int}/adjustments")]
    public async Task<IActionResult> Adjust(int id, [FromBody] TrainingAdjustmentInput input) => Result(await _training.AdjustAssignment(User, id, input));
    [HttpPost("me/{id:int}/acknowledgement")]
    public async Task<IActionResult> Acknowledge(int id, [FromBody] TrainingAcknowledgementInput input) => Result(await _training.Acknowledge(User,id,input));
    [HttpPost("me/{id:int}/blocks/{blockId:int}/video-session")]
    public async Task<IActionResult> BlockSession(int id,int blockId) => Result(await _training.BlockVideo(User,id,blockId,null));
    [HttpPost("me/{id:int}/blocks/{blockId:int}/video-progress")]
    public async Task<IActionResult> BlockProgress(int id,int blockId,[FromBody] TrainingVideoProgressInput input) => Result(await _training.BlockVideo(User,id,blockId,input));
    [HttpPost("admin/media")]
    [RequestSizeLimit(101 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 101 * 1024 * 1024)]
    public async Task<IActionResult> Upload(IFormFile file,[FromServices] TrainingMediaStorage storage) => Result(await _training.UploadMedia(User,file,storage));
    [HttpGet("media/{assetId:int}")]
    public async Task<IActionResult> Media(int assetId,[FromServices] TrainingMediaStorage storage)
    {
        var asset=await _training.ReadMedia(User,assetId);
        Response.Headers.CacheControl="private, no-store";
        Response.Headers["X-Content-Type-Options"]="nosniff";
        return PhysicalFile(storage.PathFor(asset.StorageKey),asset.ContentType, enableRangeProcessing: true);
    }
}
