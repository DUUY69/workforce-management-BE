using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Middleware;
using WorkforceManagement.Api.Models;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Route("api/cameras")]
public class CamerasController : ControllerBase
{
	private readonly AppDbContext _db;

	public CamerasController(AppDbContext db)
	{
		_db = db;
	}

	/// <summary>
	/// Service AI gọi (API key) để biết những cửa hàng nào đang bật camera check-in.
	/// </summary>
	[HttpGet("active")]
	[AllowAnonymous]
	[ApiKeyAuthorize]
	public async Task<IActionResult> GetActive()
	{
		// Bật camera là đủ để AI chạy. Nếu KHÔNG nhập nguồn → dùng webcam mặc định của máy
		// chủ (webcam://0). Nếu có nhập RTSP/đường dẫn thì dùng đúng nguồn đó.
		var rows = await (from s in _db.Stores
			where s.IsActive && s.CheckinCameraEnabled
			orderby s.Name
			select new
			{
				s.Id,
				s.Name,
				s.CheckinCameraRtsp,
				s.CheckinRoi
			}).ToListAsync();
		var data = rows.Select(s => new
		{
			storeId = s.Id,
			storeName = s.Name,
			rtsp = string.IsNullOrWhiteSpace(s.CheckinCameraRtsp) ? "webcam://0" : s.CheckinCameraRtsp,
			roi = s.CheckinRoi
		}).ToList();
		return Ok(ApiResponse<object>.Ok(data));
	}

	/// <summary>
	/// Service AI gọi (API key) sau khi lưu/xóa ảnh khuôn mặt để cập nhật trạng thái.
	/// </summary>
	[HttpPost("face-registered")]
	[AllowAnonymous]
	[ApiKeyAuthorize]
	public async Task<IActionResult> SetFaceRegistered([FromBody] FaceRegisteredDto dto)
	{
		Employee emp = await _db.Employees.FirstOrDefaultAsync((Employee e) => e.EmployeeCode == dto.EmployeeCode);
		if (emp == null)
		{
			return NotFound(ApiResponse.Fail($"Không tìm thấy nhân viên {dto.EmployeeCode}."));
		}
		emp.FaceRegistered = dto.Registered;
		emp.FaceUpdatedAt = DateTime.UtcNow;
		emp.UpdatedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Đã cập nhật trạng thái khuôn mặt."));
	}

	/// <summary>
	/// Service AI gọi (API key) để ghi 1 sự kiện nhận diện khuôn mặt (đã điều tiết tần suất ở AI).
	/// </summary>
	[HttpPost("recognition-log")]
	[AllowAnonymous]
	[ApiKeyAuthorize]
	public async Task<IActionResult> AddRecognitionLog([FromBody] RecognitionLogDto dto)
	{
		Employee emp = await _db.Employees.FirstOrDefaultAsync((Employee e) => e.EmployeeCode == dto.EmployeeCode);
		if (emp == null)
		{
			return NotFound(ApiResponse.Fail($"Không tìm thấy nhân viên {dto.EmployeeCode}."));
		}
		_db.FaceRecognitionLogs.Add(new FaceRecognitionLog
		{
			EmployeeId = emp.Id,
			StoreId = dto.StoreId,
			Confidence = Math.Round(Math.Clamp(dto.Confidence, 0m, 100m), 2),
			RecognizedAt = DateTime.Now
		});
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Đã ghi log nhận diện."));
	}

	/// <summary>
	/// Admin/Quản lý xem lịch sử nhận diện của 1 nhân viên (mới nhất trước).
	/// </summary>
	[HttpGet("recognition-history")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetRecognitionHistory([FromQuery] int employeeId, [FromQuery] DateOnly? date, [FromQuery] int take = 200)
	{
		if (employeeId <= 0)
		{
			return BadRequest(ApiResponse.Fail("Thiếu employeeId."));
		}
		take = Math.Clamp(take, 1, 1000);
		var q = _db.FaceRecognitionLogs.AsNoTracking().Where(l => l.EmployeeId == employeeId);
		if (date.HasValue)
		{
			DateTime from = date.Value.ToDateTime(TimeOnly.MinValue);
			DateTime to = from.AddDays(1);
			q = q.Where(l => l.RecognizedAt >= from && l.RecognizedAt < to);
		}
		var rows = await q.OrderByDescending(l => l.RecognizedAt)
			.Take(take)
			.Select(l => new
			{
				id = l.Id,
				storeId = l.StoreId,
				storeName = l.Store != null ? l.Store.Name : null,
				confidence = l.Confidence,
				recognizedAt = l.RecognizedAt
			})
			.ToListAsync();
		return Ok(ApiResponse<object>.Ok(rows));
	}
}

public class FaceRegisteredDto
{
	public string EmployeeCode { get; set; } = "";

	public bool Registered { get; set; } = true;
}

public class RecognitionLogDto
{
	public string EmployeeCode { get; set; } = "";

	public int? StoreId { get; set; }

	public decimal Confidence { get; set; }
}
