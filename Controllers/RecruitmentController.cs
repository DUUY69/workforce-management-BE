using System.Security.Claims;
using System.Text.RegularExpressions;
using BCrypt.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models;
using WorkforceManagement.Api.Models.Recruitment;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Route("api/recruitment")]
public class RecruitmentController : ControllerBase
{
	private static readonly HashSet<string> JobStatuses = new(StringComparer.Ordinal) { "Draft", "Open", "Closed" };
	private static readonly HashSet<string> AppStatuses = new(StringComparer.Ordinal) { "New", "Screening", "Interview", "Offer", "Hired", "Rejected" };

	private readonly AppDbContext _db;
	private readonly IWebHostEnvironment _env;
	private readonly RecruitmentEmailService _email;

	public RecruitmentController(AppDbContext db, IWebHostEnvironment env, RecruitmentEmailService email)
	{
		_db = db;
		_env = env;
		_email = email;
	}

	private int CurrentUserId => int.Parse(User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier") ?? "0");

	// ── Public ────────────────────────────────────────────────────────────────

	[HttpGet("page-sections")]
	[AllowAnonymous]
	public async Task<IActionResult> GetPublicPageSections()
	{
		var list = await _db.CareerPageSections
			.Where(s => s.IsActive)
			.OrderBy(s => s.SortOrder)
			.ToListAsync();
		return Ok(ApiResponse<List<CareerPageSectionDto>>.Ok(list.Select(MapSectionDto).ToList()));
	}

	/// <summary>CMS schema form đăng ký (trang tuyendung — dùng chung BE chấm công).</summary>
	[HttpGet("apply-form")]
	[AllowAnonymous]
	public async Task<IActionResult> GetApplyForm()
	{
		var section = await _db.CareerPageSections.FirstOrDefaultAsync(s => s.SectionKey == ApplyFormSchemaSeed.SectionKey);
		if (section == null || string.IsNullOrWhiteSpace(section.ExtraJson))
		{
			return Ok(ApiResponse<ApplyFormSchemaDto>.Ok(new ApplyFormSchemaDto
			{
				Title = "Form đăng ký phỏng vấn",
				Subtitle = "UNI GROUPS",
				ExtraJson = ApplyFormSchemaSeed.DefaultExtraJson,
				IsActive = true
			}));
		}
		return Ok(ApiResponse<ApplyFormSchemaDto>.Ok(MapApplyFormDto(section)));
	}

	[HttpGet("admin/apply-form")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> GetAdminApplyForm()
	{
		var section = await _db.CareerPageSections.FirstOrDefaultAsync(s => s.SectionKey == ApplyFormSchemaSeed.SectionKey);
		if (section == null)
		{
			return Ok(ApiResponse<ApplyFormSchemaDto>.Ok(new ApplyFormSchemaDto
			{
				Title = "Form đăng ký phỏng vấn",
				ExtraJson = ApplyFormSchemaSeed.DefaultExtraJson,
				IsActive = true
			}));
		}
		return Ok(ApiResponse<ApplyFormSchemaDto>.Ok(MapApplyFormDto(section)));
	}

	[HttpPut("admin/apply-form")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> SaveApplyForm([FromBody] SaveApplyFormSchemaDto dto)
	{
		if (string.IsNullOrWhiteSpace(dto.ExtraJson))
			return BadRequest(ApiResponse.Fail("ExtraJson (schema form) không được trống."));
		try { System.Text.Json.JsonDocument.Parse(dto.ExtraJson); }
		catch { return BadRequest(ApiResponse.Fail("ExtraJson không phải JSON hợp lệ.")); }

		var section = await _db.CareerPageSections.FirstOrDefaultAsync(s => s.SectionKey == ApplyFormSchemaSeed.SectionKey);
		if (section == null)
		{
			section = new CareerPageSection { SectionKey = ApplyFormSchemaSeed.SectionKey, SortOrder = 100 };
			_db.CareerPageSections.Add(section);
		}
		section.Title = string.IsNullOrWhiteSpace(dto.Title) ? "Form đăng ký phỏng vấn" : dto.Title.Trim();
		section.Subtitle = dto.Subtitle?.Trim();
		section.ExtraJson = dto.ExtraJson;
		section.IsActive = dto.IsActive;
		section.UpdatedAt = DateTime.UtcNow;
		section.UpdatedBy = CurrentUserId;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse<ApplyFormSchemaDto>.Ok(MapApplyFormDto(section), "Đã lưu form ứng tuyển."));
	}

	[HttpGet("jobs")]
	[AllowAnonymous]
	public async Task<IActionResult> GetPublicJobs()
	{
		var list = await _db.JobPostings
			.Include(j => j.Store)
			.Where(j => j.Status == "Open")
			.OrderByDescending(j => j.PublishedAt)
			.ToListAsync();
		return Ok(ApiResponse<List<JobPostingDto>>.Ok(list.Select(j => MapJobDto(j, 0)).ToList()));
	}

	[HttpGet("jobs/{slug}")]
	[AllowAnonymous]
	public async Task<IActionResult> GetPublicJob(string slug)
	{
		var job = await _db.JobPostings.Include(j => j.Store)
			.FirstOrDefaultAsync(j => j.Slug == slug && j.Status == "Open");
		if (job == null) return NotFound(ApiResponse.Fail("Không tìm thấy tin tuyển dụng."));
		return Ok(ApiResponse<JobPostingDto>.Ok(MapJobDto(job, 0)));
	}

	[HttpGet("blog")]
	[AllowAnonymous]
	public async Task<IActionResult> GetPublicBlog()
	{
		var list = await _db.CareerBlogPosts
			.Where(b => b.IsPublished)
			.OrderByDescending(b => b.PublishedAt)
			.Take(20)
			.ToListAsync();
		return Ok(ApiResponse<List<CareerBlogPostDto>>.Ok(list.Select(MapBlogDto).ToList()));
	}

	[HttpGet("blog/{slug}")]
	[AllowAnonymous]
	public async Task<IActionResult> GetPublicBlogPost(string slug)
	{
		var post = await _db.CareerBlogPosts
			.FirstOrDefaultAsync(b => b.Slug == slug && b.IsPublished);
		if (post == null) return NotFound(ApiResponse.Fail("Không tìm thấy bài viết."));
		return Ok(ApiResponse<CareerBlogPostDto>.Ok(MapBlogDto(post)));
	}

	[HttpGet("stores")]
	[AllowAnonymous]
	public async Task<IActionResult> GetPublicStores()
	{
		var list = await _db.Stores
			.Where(s => s.IsActive)
			.OrderBy(s => s.Name)
			.Select(s => new CareerStoreDto
			{
				Id = s.Id,
				Name = s.Name,
				Address = s.Address,
				Brand = s.Brand,
				Area = s.Area
			})
			.ToListAsync();
		return Ok(ApiResponse<List<CareerStoreDto>>.Ok(list));
	}

	[HttpPost("apply")]
	[AllowAnonymous]
	public async Task<IActionResult> SubmitApplication([FromBody] SubmitJobApplicationDto dto)
	{
		if (string.IsNullOrWhiteSpace(dto.FullName))
			return BadRequest(ApiResponse.Fail("Họ tên không được để trống."));
		if (string.IsNullOrWhiteSpace(dto.Phone) && string.IsNullOrWhiteSpace(dto.Email))
			return BadRequest(ApiResponse.Fail("Cần ít nhất SĐT hoặc email."));

		var jobPostingId = dto.JobPostingId;
		if (jobPostingId > 0)
		{
			var specific = await _db.JobPostings.FindAsync(jobPostingId);
			if (specific == null || specific.Status != "Open")
				jobPostingId = 0;
		}
		if (jobPostingId <= 0)
			jobPostingId = await GetOrCreateGeneralJobPostingIdAsync();

		var job = await _db.JobPostings.FindAsync(jobPostingId);
		if (job == null || job.Status != "Open")
			return BadRequest(ApiResponse.Fail("Tin tuyển dụng không hợp lệ hoặc đã đóng."));

		DateOnly? dob = null;
		if (!string.IsNullOrWhiteSpace(dto.DateOfBirth) && DateOnly.TryParse(dto.DateOfBirth, out var parsed))
			dob = parsed;

		var address = dto.Address?.Trim();
		if (string.IsNullOrWhiteSpace(address) && !string.IsNullOrWhiteSpace(dto.AnswersJson))
		{
			try
			{
				using var doc = System.Text.Json.JsonDocument.Parse(dto.AnswersJson);
				var root = doc.RootElement;
				var province = root.TryGetProperty("province", out var p) ? p.GetString() : null;
				var detail = root.TryGetProperty("addressDetail", out var d) ? d.GetString() : null;
				address = string.Join(", ", new[] { detail, province }.Where(x => !string.IsNullOrWhiteSpace(x)));
			}
			catch { /* ignore */ }
		}

		var app = new JobApplication
		{
			JobPostingId = jobPostingId,
			FullName = dto.FullName.Trim(),
			DateOfBirth = dob,
			Gender = dto.Gender?.Trim(),
			Phone = dto.Phone?.Trim(),
			Email = dto.Email?.Trim(),
			NationalId = dto.NationalId?.Trim(),
			Address = address,
			EducationLevel = dto.EducationLevel?.Trim(),
			EmergencyContact = dto.EmergencyContact?.Trim(),
			PreferredStoreId = dto.PreferredStoreId,
			AnswersJson = dto.AnswersJson,
			Status = "New"
		};
		_db.JobApplications.Add(app);
		await _db.SaveChangesAsync();
		return Ok(ApiResponse<object>.Ok(new { id = app.Id }, "Đã gửi hồ sơ thành công. Chúng tôi sẽ liên hệ sớm."));
	}

	// ── Admin: Page sections ──────────────────────────────────────────────────

	[HttpGet("admin/page-sections")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> GetAllPageSections()
	{
		var list = await _db.CareerPageSections.OrderBy(s => s.SortOrder).ToListAsync();
		return Ok(ApiResponse<List<CareerPageSectionDto>>.Ok(list.Select(MapSectionDto).ToList()));
	}

	[HttpPut("admin/page-sections/{sectionKey}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> UpdatePageSection(string sectionKey, [FromBody] SaveCareerPageSectionDto dto)
	{
		var section = await _db.CareerPageSections.FirstOrDefaultAsync(s => s.SectionKey == sectionKey);
		if (section == null)
		{
			section = new CareerPageSection { SectionKey = sectionKey };
			_db.CareerPageSections.Add(section);
		}
		section.Title = dto.Title?.Trim();
		section.Subtitle = dto.Subtitle?.Trim();
		section.Content = dto.Content;
		section.ImageUrl = dto.ImageUrl?.Trim();
		section.ExtraJson = dto.ExtraJson;
		section.SortOrder = dto.SortOrder;
		section.IsActive = dto.IsActive;
		section.UpdatedAt = DateTime.UtcNow;
		section.UpdatedBy = CurrentUserId;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse<CareerPageSectionDto>.Ok(MapSectionDto(section), "Đã lưu nội dung."));
	}

	[HttpPost("admin/upload-image")]
	[Authorize(Roles = "Admin")]
	[RequestSizeLimit(5 * 1024 * 1024)]
	public async Task<IActionResult> UploadImage(IFormFile file)
	{
		if (file == null || file.Length == 0)
			return BadRequest(ApiResponse.Fail("Chưa chọn file."));
		var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
		if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".gif"))
			return BadRequest(ApiResponse.Fail("Chỉ hỗ trợ ảnh jpg, png, webp, gif."));

		var dir = Path.Combine(_env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot"), "uploads", "careers");
		Directory.CreateDirectory(dir);
		var fileName = $"{Guid.NewGuid():N}{ext}";
		var path = Path.Combine(dir, fileName);
		await using (var stream = System.IO.File.Create(path))
			await file.CopyToAsync(stream);

		var url = $"/uploads/careers/{fileName}";
		return Ok(ApiResponse<object>.Ok(new { url }, "Upload thành công."));
	}

	// ── Admin: Jobs ───────────────────────────────────────────────────────────

	[HttpGet("admin/jobs")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> GetAdminJobs()
	{
		var jobs = await _db.JobPostings.Include(j => j.Store).OrderByDescending(j => j.CreatedAt).ToListAsync();
		var counts = await _db.JobApplications.GroupBy(a => a.JobPostingId)
			.Select(g => new { JobPostingId = g.Key, Count = g.Count() })
			.ToDictionaryAsync(x => x.JobPostingId, x => x.Count);
		return Ok(ApiResponse<List<JobPostingDto>>.Ok(
			jobs.Select(j => MapJobDto(j, counts.GetValueOrDefault(j.Id))).ToList()));
	}

	[HttpPost("admin/jobs")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> CreateJob([FromBody] SaveJobPostingDto dto)
	{
		var (valid, err) = ValidateJobDto(dto);
		if (!valid) return BadRequest(ApiResponse.Fail(err!));

		var slug = await EnsureUniqueJobSlug(Slugify(dto.Slug ?? dto.Title));
		var now = DateTime.UtcNow;
		var job = new JobPosting
		{
			Title = dto.Title.Trim(),
			Slug = slug,
			Department = dto.Department?.Trim(),
			Location = dto.Location?.Trim(),
			StoreId = dto.StoreId,
			Description = dto.Description,
			Requirements = dto.Requirements,
			Benefits = dto.Benefits,
			Status = dto.Status,
			PublishedAt = dto.Status == "Open" ? now : null,
			ClosedAt = dto.Status == "Closed" ? now : null
		};
		_db.JobPostings.Add(job);
		await _db.SaveChangesAsync();
		return Ok(ApiResponse<JobPostingDto>.Ok(MapJobDto(await LoadJob(job.Id), 0), "Đã tạo tin tuyển dụng."));
	}

	[HttpPut("admin/jobs/{id:int}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> UpdateJob(int id, [FromBody] SaveJobPostingDto dto)
	{
		var job = await _db.JobPostings.FindAsync(id);
		if (job == null) return NotFound(ApiResponse.Fail("Không tìm thấy tin."));
		var (valid, err) = ValidateJobDto(dto);
		if (!valid) return BadRequest(ApiResponse.Fail(err!));

		if (!string.IsNullOrWhiteSpace(dto.Slug) && dto.Slug != job.Slug)
			job.Slug = await EnsureUniqueJobSlug(Slugify(dto.Slug), id);

		var wasOpen = job.Status == "Open";
		job.Title = dto.Title.Trim();
		job.Department = dto.Department?.Trim();
		job.Location = dto.Location?.Trim();
		job.StoreId = dto.StoreId;
		job.Description = dto.Description;
		job.Requirements = dto.Requirements;
		job.Benefits = dto.Benefits;
		job.Status = dto.Status;
		job.UpdatedAt = DateTime.UtcNow;
		if (dto.Status == "Open" && !wasOpen) job.PublishedAt = DateTime.UtcNow;
		if (dto.Status == "Closed") job.ClosedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse<JobPostingDto>.Ok(MapJobDto(await LoadJob(job.Id), 0), "Đã cập nhật."));
	}

	[HttpDelete("admin/jobs/{id:int}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> DeleteJob(int id)
	{
		var job = await _db.JobPostings.FindAsync(id);
		if (job == null) return NotFound(ApiResponse.Fail("Không tìm thấy tin."));
		var hasApps = await _db.JobApplications.AnyAsync(a => a.JobPostingId == id);
		if (hasApps) return BadRequest(ApiResponse.Fail("Không xóa được — đã có hồ sơ ứng tuyển."));
		_db.JobPostings.Remove(job);
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Đã xóa tin tuyển dụng."));
	}

	// ── Admin + Manager: Applications ─────────────────────────────────────────

	[HttpGet("admin/applications")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetApplications([FromQuery] string? status, [FromQuery] int? jobId)
	{
		var scope = new UserStoreScope(_db, User);
		var q = _db.JobApplications
			.Include(a => a.JobPosting)
			.Include(a => a.PreferredStore)
			.Include(a => a.AssignedStore)
			.AsQueryable();

		if (scope.IsManager)
		{
			var storeIds = await scope.GetManagedStoreIdsAsync() ?? new List<int>();
			// QL chỉ thấy hồ sơ đã được Admin chuyển tới cửa hàng mình
			q = q.Where(a => a.AssignedStoreId.HasValue && storeIds.Contains(a.AssignedStoreId.Value));
		}

		if (!string.IsNullOrWhiteSpace(status)) q = q.Where(a => a.Status == status);
		if (jobId.HasValue) q = q.Where(a => a.JobPostingId == jobId);
		var list = await q.OrderByDescending(a => a.SubmittedAt).ToListAsync();
		return Ok(ApiResponse<List<JobApplicationDto>>.Ok(list.Select(MapAppDto).ToList()));
	}

	[HttpPost("admin/applications/{id:int}/assign")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> AssignApplication(int id, [FromBody] AssignApplicationDto dto)
	{
		if (dto.StoreId <= 0)
			return BadRequest(ApiResponse.Fail("Chọn cửa hàng để chuyển hồ sơ."));
		var store = await _db.Stores.FindAsync(dto.StoreId);
		if (store == null || !store.IsActive)
			return BadRequest(ApiResponse.Fail("Cửa hàng không hợp lệ."));

		var app = await _db.JobApplications
			.Include(a => a.JobPosting)
			.Include(a => a.PreferredStore)
			.Include(a => a.AssignedStore)
			.FirstOrDefaultAsync(a => a.Id == id);
		if (app == null) return NotFound(ApiResponse.Fail("Không tìm thấy hồ sơ."));

		app.AssignedStoreId = dto.StoreId;
		app.AssignedAt = DateTime.UtcNow;
		app.AssignedBy = CurrentUserId;
		if (!app.PreferredStoreId.HasValue)
			app.PreferredStoreId = dto.StoreId;
		if (app.Status is "New" or "Rejected")
			app.Status = "Screening";
		if (!string.IsNullOrWhiteSpace(dto.Notes))
		{
			var note = $"[Chuyển CH] {store.Name}: {dto.Notes.Trim()}";
			app.Notes = string.IsNullOrWhiteSpace(app.Notes) ? note : $"{app.Notes}\n{note}";
		}
		else
		{
			var note = $"[Chuyển CH] {store.Name}";
			app.Notes = string.IsNullOrWhiteSpace(app.Notes) ? note : $"{app.Notes}\n{note}";
		}
		app.ReviewedBy = CurrentUserId;
		app.ReviewedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();

		app.AssignedStore = store;
		return Ok(ApiResponse<JobApplicationDto>.Ok(MapAppDto(app), $"Đã chuyển hồ sơ tới {store.Name}. Quản lý cửa hàng sẽ thấy ứng viên này."));
	}

	[HttpPut("admin/applications/{id:int}/status")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> UpdateApplicationStatus(int id, [FromBody] UpdateApplicationStatusDto dto)
	{
		if (!AppStatuses.Contains(dto.Status))
			return BadRequest(ApiResponse.Fail("Trạng thái không hợp lệ."));
		var app = await _db.JobApplications.Include(a => a.JobPosting).Include(a => a.PreferredStore).Include(a => a.AssignedStore)
			.FirstOrDefaultAsync(a => a.Id == id);
		if (app == null) return NotFound(ApiResponse.Fail("Không tìm thấy hồ sơ."));

		var accessErr = await EnsureCanManageApplicationAsync(app);
		if (accessErr != null) return accessErr;

		app.Status = dto.Status;
		if (dto.Notes != null) app.Notes = dto.Notes.Trim();
		app.ReviewedBy = CurrentUserId;
		app.ReviewedAt = DateTime.UtcNow;

		object? hireInfo = null;
		if (dto.Status == "Hired" && !app.EmployeeId.HasValue && dto.AutoCreateEmployee)
		{
			var (ok, err, info) = await TryCreateEmployeeFromApplicationAsync(app, dto.Username, dto.Password, dto.StartDate);
			if (!ok) return BadRequest(ApiResponse.Fail(err!));
			hireInfo = info;
		}
		else
		{
			await _db.SaveChangesAsync();
		}

		var msg = hireInfo != null ? "Đã tuyển và tạo tài khoản nhân viên." : "Đã cập nhật trạng thái.";
		return Ok(ApiResponse<object>.Ok(new { application = MapAppDto(app), employee = hireInfo }, msg));
	}

	[HttpPost("admin/applications/{id:int}/send-interview-invite")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> SendInterviewInvite(int id, [FromBody] SendInterviewInviteDto dto, CancellationToken ct)
	{
		if (string.IsNullOrWhiteSpace(dto.InterviewAt))
			return BadRequest(ApiResponse.Fail("Chọn ngày giờ phỏng vấn."));
		if (string.IsNullOrWhiteSpace(dto.Location))
			return BadRequest(ApiResponse.Fail("Nhập địa điểm phỏng vấn."));

		if (!DateTime.TryParse(dto.InterviewAt, out var interviewAt))
			return BadRequest(ApiResponse.Fail("Ngày giờ không hợp lệ."));

		var app = await _db.JobApplications
			.Include(a => a.JobPosting)
			.Include(a => a.PreferredStore)
			.Include(a => a.AssignedStore)
			.FirstOrDefaultAsync(a => a.Id == id, ct);
		if (app == null) return NotFound(ApiResponse.Fail("Không tìm thấy hồ sơ."));

		var accessErr = await EnsureCanManageApplicationAsync(app);
		if (accessErr != null) return accessErr;

		if (!app.AssignedStoreId.HasValue)
			return BadRequest(ApiResponse.Fail("Admin chưa chuyển hồ sơ cho quản lý cửa hàng — chưa gửi được lịch phỏng vấn."));
		if (string.IsNullOrWhiteSpace(app.Email))
			return BadRequest(ApiResponse.Fail("Hồ sơ chưa có email — không thể gửi lịch phỏng vấn."));

		try
		{
			await _email.SendInterviewInviteAsync(
				app.Email!,
				app.FullName,
				app.JobPosting?.Title ?? "Ứng viên",
				interviewAt,
				dto.Location.Trim(),
				dto.Message,
				ct);
		}
		catch (InvalidOperationException ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
		catch (Exception ex)
		{
			return BadRequest(ApiResponse.Fail($"Gửi email thất bại: {ex.Message}"));
		}

		var whenText = interviewAt.ToString("dd/MM/yyyy HH:mm");
		var inviteNote = $"[Phỏng vấn] {whenText} — {dto.Location.Trim()}";
		app.Status = "Interview";
		app.Notes = string.IsNullOrWhiteSpace(app.Notes)
			? inviteNote
			: $"{app.Notes}\n{inviteNote}";
		app.ReviewedBy = CurrentUserId;
		app.ReviewedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync(ct);

		return Ok(ApiResponse<JobApplicationDto>.Ok(MapAppDto(app), $"Đã gửi lịch phỏng vấn tới {app.Email}."));
	}

	[HttpPost("admin/applications/{id:int}/convert-to-employee")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> ConvertToEmployee(int id, [FromBody] ConvertApplicationDto dto)
	{
		var app = await _db.JobApplications
			.Include(a => a.JobPosting)
			.Include(a => a.PreferredStore)
			.Include(a => a.AssignedStore)
			.FirstOrDefaultAsync(a => a.Id == id);
		if (app == null) return NotFound(ApiResponse.Fail("Không tìm thấy hồ sơ."));

		var accessErr = await EnsureCanManageApplicationAsync(app);
		if (accessErr != null) return accessErr;

		var (ok, err, info) = await TryCreateEmployeeFromApplicationAsync(app, dto.Username, dto.Password, dto.StartDate);
		if (!ok) return BadRequest(ApiResponse.Fail(err!));
		return Ok(ApiResponse<object>.Ok(info!, "Đã tạo nhân viên từ hồ sơ."));
	}

	// ── Admin: Blog ───────────────────────────────────────────────────────────

	[HttpGet("admin/blog")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> GetAdminBlog()
	{
		var list = await _db.CareerBlogPosts.OrderByDescending(b => b.CreatedAt).ToListAsync();
		return Ok(ApiResponse<List<CareerBlogPostDto>>.Ok(list.Select(MapBlogDto).ToList()));
	}

	[HttpPost("admin/blog")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> CreateBlog([FromBody] SaveCareerBlogPostDto dto)
	{
		if (string.IsNullOrWhiteSpace(dto.Title))
			return BadRequest(ApiResponse.Fail("Tiêu đề không được để trống."));
		var slug = await EnsureUniqueBlogSlug(Slugify(dto.Slug ?? dto.Title));
		var now = DateTime.UtcNow;
		var post = new CareerBlogPost
		{
			Title = dto.Title.Trim(),
			Slug = slug,
			Summary = dto.Summary?.Trim(),
			Content = dto.Content,
			CoverImageUrl = dto.CoverImageUrl?.Trim(),
			IsPublished = dto.IsPublished,
			PublishedAt = dto.IsPublished ? now : null
		};
		_db.CareerBlogPosts.Add(post);
		await _db.SaveChangesAsync();
		return Ok(ApiResponse<CareerBlogPostDto>.Ok(MapBlogDto(post), "Đã tạo bài viết."));
	}

	[HttpPut("admin/blog/{id:int}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> UpdateBlog(int id, [FromBody] SaveCareerBlogPostDto dto)
	{
		var post = await _db.CareerBlogPosts.FindAsync(id);
		if (post == null) return NotFound(ApiResponse.Fail("Không tìm thấy bài viết."));
		if (string.IsNullOrWhiteSpace(dto.Title))
			return BadRequest(ApiResponse.Fail("Tiêu đề không được để trống."));
		if (!string.IsNullOrWhiteSpace(dto.Slug) && dto.Slug != post.Slug)
			post.Slug = await EnsureUniqueBlogSlug(Slugify(dto.Slug), id);
		var wasPublished = post.IsPublished;
		post.Title = dto.Title.Trim();
		post.Summary = dto.Summary?.Trim();
		post.Content = dto.Content;
		post.CoverImageUrl = dto.CoverImageUrl?.Trim();
		post.IsPublished = dto.IsPublished;
		post.UpdatedAt = DateTime.UtcNow;
		if (dto.IsPublished && !wasPublished) post.PublishedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse<CareerBlogPostDto>.Ok(MapBlogDto(post), "Đã cập nhật."));
	}

	[HttpDelete("admin/blog/{id:int}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> DeleteBlog(int id)
	{
		var post = await _db.CareerBlogPosts.FindAsync(id);
		if (post == null) return NotFound(ApiResponse.Fail("Không tìm thấy bài viết."));
		_db.CareerBlogPosts.Remove(post);
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Đã xóa bài viết."));
	}

	// ── Helpers ───────────────────────────────────────────────────────────────

	private async Task<IActionResult?> EnsureCanManageApplicationAsync(JobApplication app)
	{
		var scope = new UserStoreScope(_db, User);
		if (scope.IsAdmin) return null;
		if (!scope.IsManager)
			return StatusCode(403, ApiResponse.Fail("Không có quyền."));
		if (!app.AssignedStoreId.HasValue)
			return StatusCode(403, ApiResponse.Fail("Hồ sơ chưa được Admin chuyển tới cửa hàng."));
		if (!await scope.CanAccessStoreAsync(app.AssignedStoreId.Value))
			return StatusCode(403, ApiResponse.Fail("Hồ sơ không thuộc cửa hàng bạn quản lý."));
		return null;
	}

	private async Task<(bool ok, string? error, object? info)> TryCreateEmployeeFromApplicationAsync(
		JobApplication app, string? username, string? password, string? startDate)
	{
		if (app.EmployeeId.HasValue)
			return (false, "Hồ sơ đã được chuyển thành nhân viên.", null);

		if (!app.AssignedStoreId.HasValue)
			return (false, "Admin chưa chuyển hồ sơ cho QL cửa hàng — chưa tạo được nhân viên.", null);

		var storeId = app.AssignedStoreId;

		var email = (app.Email ?? "").Trim();
		if (string.IsNullOrWhiteSpace(email))
		{
			// fallback synthetic email from phone
			var phoneDigits = new string((app.Phone ?? "").Where(char.IsDigit).ToArray());
			if (phoneDigits.Length < 8)
				return (false, "Hồ sơ thiếu email và SĐT — không tạo được tài khoản.", null);
			email = $"{phoneDigits}@employee.unigroups.vn";
		}

		var userName = string.IsNullOrWhiteSpace(username)
			? BuildAutoUsername(app)
			: username.Trim();
		var pwd = string.IsNullOrWhiteSpace(password) ? "123456" : password;

		if (await _db.Users.AnyAsync(u => u.Username == userName))
			return (false, $"Username '{userName}' đã tồn tại — chọn username khác.", null);
		if (await _db.Users.AnyAsync(u => u.Email == email))
			return (false, $"Email '{email}' đã tồn tại — không tạo trùng tài khoản.", null);

		await using var tx = await _db.Database.BeginTransactionAsync();
		try
		{
			var user = new User
			{
				Username = userName,
				Email = email,
				PasswordHash = BCrypt.Net.BCrypt.HashPassword(pwd),
				Role = "Employee"
			};
			_db.Users.Add(user);
			await _db.SaveChangesAsync();

			var code = await GenerateNextEmployeeCodeAsync();
			var sd = DateOnly.TryParse(startDate, out var parsed) ? parsed : DateOnly.FromDateTime(DateTime.Today);
			var emp = new Employee
			{
				UserId = user.Id,
				EmployeeCode = code,
				FullName = app.FullName,
				DateOfBirth = app.DateOfBirth,
				Gender = app.Gender,
				NationalId = app.NationalId,
				Phone = app.Phone,
				Address = app.Address,
				EducationLevel = app.EducationLevel,
				EmergencyContact = app.EmergencyContact,
				StartDate = sd,
				PrimaryStoreId = storeId
			};
			_db.Employees.Add(emp);
			await _db.SaveChangesAsync();
			_db.EmployeeStores.Add(new EmployeeStore { EmployeeId = emp.Id, StoreId = storeId.Value });
			app.EmployeeId = emp.Id;
			app.Status = "Hired";
			app.PreferredStoreId ??= storeId;
			app.ReviewedBy = CurrentUserId;
			app.ReviewedAt = DateTime.UtcNow;
			await _db.SaveChangesAsync();
			await tx.CommitAsync();
			return (true, null, new { employeeId = emp.Id, employeeCode = code, username = userName, temporaryPassword = string.IsNullOrWhiteSpace(password) ? pwd : null });
		}
		catch (Exception ex)
		{
			await tx.RollbackAsync();
			return (false, "Lỗi tạo nhân viên: " + ex.Message, null);
		}
	}

	private static string BuildAutoUsername(JobApplication app)
	{
		var phone = new string((app.Phone ?? "").Where(char.IsDigit).ToArray());
		if (phone.Length >= 8) return $"nv{phone[^8..]}";
		var slug = Regex.Replace(app.FullName.ToLowerInvariant(), @"[^a-z0-9]+", "");
		if (string.IsNullOrEmpty(slug)) slug = "nv";
		return $"{slug}{app.Id}";
	}

	private async Task<JobPosting> LoadJob(int id) =>
		await _db.JobPostings.Include(j => j.Store).FirstAsync(j => j.Id == id);

	private static (bool valid, string? error) ValidateJobDto(SaveJobPostingDto dto)
	{
		if (string.IsNullOrWhiteSpace(dto.Title)) return (false, "Tiêu đề không được để trống.");
		if (!JobStatuses.Contains(dto.Status)) return (false, "Status không hợp lệ.");
		return (true, null);
	}

	private static string Slugify(string input)
	{
		var s = input.Trim().ToLowerInvariant();
		s = Regex.Replace(s, @"[àáạảãâầấậẩẫăằắặẳẵ]", "a");
		s = Regex.Replace(s, @"[èéẹẻẽêềếệểễ]", "e");
		s = Regex.Replace(s, @"[ìíịỉĩ]", "i");
		s = Regex.Replace(s, @"[òóọỏõôồốộổỗơờớợởỡ]", "o");
		s = Regex.Replace(s, @"[ùúụủũưừứựửữ]", "u");
		s = Regex.Replace(s, @"[ỳýỵỷỹ]", "y");
		s = Regex.Replace(s, @"[đ]", "d");
		s = Regex.Replace(s, @"[^a-z0-9\s-]", "");
		s = Regex.Replace(s, @"\s+", "-");
		s = Regex.Replace(s, @"-+", "-").Trim('-');
		return string.IsNullOrEmpty(s) ? "post" : s;
	}

	private async Task<string> EnsureUniqueJobSlug(string baseSlug, int? excludeId = null)
	{
		var slug = baseSlug;
		var i = 1;
		while (await _db.JobPostings.AnyAsync(j => j.Slug == slug && (!excludeId.HasValue || j.Id != excludeId)))
			slug = $"{baseSlug}-{++i}";
		return slug;
	}

	private async Task<string> EnsureUniqueBlogSlug(string baseSlug, int? excludeId = null)
	{
		var slug = baseSlug;
		var i = 1;
		while (await _db.CareerBlogPosts.AnyAsync(b => b.Slug == slug && (!excludeId.HasValue || b.Id != excludeId)))
			slug = $"{baseSlug}-{++i}";
		return slug;
	}

	private async Task<string> GenerateNextEmployeeCodeAsync()
	{
		var last = await _db.Employees.OrderByDescending(e => e.Id).Select(e => e.EmployeeCode).FirstOrDefaultAsync();
		if (last != null && last.StartsWith("NV", StringComparison.OrdinalIgnoreCase) && int.TryParse(last[2..], out var n))
			return $"NV{(n + 1):D4}";
		return $"NV{(await _db.Employees.CountAsync() + 1):D4}";
	}

	private static ApplyFormSchemaDto MapApplyFormDto(CareerPageSection s) => new()
	{
		SectionKey = s.SectionKey,
		Title = s.Title,
		Subtitle = s.Subtitle,
		ExtraJson = string.IsNullOrWhiteSpace(s.ExtraJson) ? ApplyFormSchemaSeed.DefaultExtraJson : s.ExtraJson!,
		IsActive = s.IsActive,
		UpdatedAt = s.UpdatedAt?.ToString("yyyy-MM-dd HH:mm")
	};

	private static CareerPageSectionDto MapSectionDto(CareerPageSection s) => new()
	{
		Id = s.Id,
		SectionKey = s.SectionKey,
		Title = s.Title,
		Subtitle = s.Subtitle,
		Content = s.Content,
		ImageUrl = s.ImageUrl,
		ExtraJson = s.ExtraJson,
		SortOrder = s.SortOrder,
		IsActive = s.IsActive,
		UpdatedAt = s.UpdatedAt?.ToString("yyyy-MM-dd HH:mm")
	};

	private static JobPostingDto MapJobDto(JobPosting j, int appCount) => new()
	{
		Id = j.Id,
		Title = j.Title,
		Slug = j.Slug,
		Department = j.Department,
		Location = j.Location,
		StoreId = j.StoreId,
		StoreName = j.Store?.Name,
		Description = j.Description,
		Requirements = j.Requirements,
		Benefits = j.Benefits,
		Status = j.Status,
		PublishedAt = j.PublishedAt?.ToString("yyyy-MM-dd HH:mm"),
		ClosedAt = j.ClosedAt?.ToString("yyyy-MM-dd HH:mm"),
		CreatedAt = j.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
		ApplicationCount = appCount
	};

	private static JobApplicationDto MapAppDto(JobApplication a) => new()
	{
		Id = a.Id,
		JobPostingId = a.JobPostingId,
		JobTitle = a.JobPosting?.Title ?? "",
		FullName = a.FullName,
		DateOfBirth = a.DateOfBirth?.ToString("yyyy-MM-dd"),
		Gender = a.Gender,
		Phone = a.Phone,
		Email = a.Email,
		NationalId = a.NationalId,
		Address = a.Address,
		EducationLevel = a.EducationLevel,
		EmergencyContact = a.EmergencyContact,
		PreferredStoreId = a.PreferredStoreId,
		PreferredStoreName = a.PreferredStore?.Name,
		AssignedStoreId = a.AssignedStoreId,
		AssignedStoreName = a.AssignedStore?.Name,
		AssignedAt = a.AssignedAt?.ToString("yyyy-MM-dd HH:mm"),
		AnswersJson = a.AnswersJson,
		Status = a.Status,
		EmployeeId = a.EmployeeId,
		Notes = a.Notes,
		SubmittedAt = a.SubmittedAt.ToString("yyyy-MM-dd HH:mm"),
		ReviewedAt = a.ReviewedAt?.ToString("yyyy-MM-dd HH:mm")
	};

	private static CareerBlogPostDto MapBlogDto(CareerBlogPost b) => new()
	{
		Id = b.Id,
		Title = b.Title,
		Slug = b.Slug,
		Summary = b.Summary,
		Content = b.Content,
		CoverImageUrl = b.CoverImageUrl,
		IsPublished = b.IsPublished,
		PublishedAt = b.PublishedAt?.ToString("yyyy-MM-dd HH:mm"),
		CreatedAt = b.CreatedAt.ToString("yyyy-MM-dd HH:mm")
	};

	/// <summary>Fallback when applicant submits without picking a specific job (general talent pool).</summary>
	private async Task<int> GetOrCreateGeneralJobPostingIdAsync()
	{
		const string slug = "ung-tuyen-chung";
		var existing = await _db.JobPostings.FirstOrDefaultAsync(j => j.Slug == slug);
		if (existing != null) return existing.Id;

		var job = new JobPosting
		{
			Title = "Đăng ký nhận tin tuyển dụng",
			Slug = slug,
			Department = "F&B",
			Location = "TP.HCM",
			Description = "<p>Hồ sơ gửi từ form đăng ký chung trên trang Careers.</p>",
			Status = "Open",
			PublishedAt = DateTime.UtcNow,
		};
		_db.JobPostings.Add(job);
		await _db.SaveChangesAsync();
		return job.Id;
	}
}
