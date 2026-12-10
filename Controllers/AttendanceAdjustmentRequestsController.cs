using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkforceManagement.Api.Models;
using WorkforceManagement.Api.Models.Attendance;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin,Manager")]
[Route("api/attendance-adjustment-requests")]
public class AttendanceAdjustmentRequestsController(AttendanceAdjustmentRequestService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        string? status,
        int? storeId,
        string? workDate,
        int? employeeId,
        int page = 1,
        int pageSize = 20)
        => Ok(ApiResponse<object>.Ok(await service.ListAsync(User, status, storeId, workDate, employeeId, page, pageSize)));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
        => Ok(ApiResponse<AttendanceAdjustmentRequestDto>.Ok(await service.GetAsync(User, id)));

    [HttpPost]
    [Authorize(Roles = "Manager")]
    public async Task<IActionResult> Create([FromBody] CreateAttendanceAdjustmentRequestDto dto)
    {
        var created = await service.CreateAsync(User, dto);
        return Ok(ApiResponse<AttendanceAdjustmentRequestDto>.Ok(created, "Đã gửi giải trình chấm công, chờ Admin duyệt."));
    }

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Approve(int id, [FromBody] ApproveAttendanceAdjustmentRequestDto? dto)
    {
        var updated = await service.ApproveAsync(User, id, dto);
        return Ok(ApiResponse<AttendanceAdjustmentRequestDto>.Ok(updated, "Đã duyệt giải trình và cập nhật chấm công."));
    }

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reject(int id, [FromBody] RejectAttendanceAdjustmentRequestDto dto)
    {
        var updated = await service.RejectAsync(User, id, dto);
        return Ok(ApiResponse<AttendanceAdjustmentRequestDto>.Ok(updated, "Đã từ chối giải trình chấm công."));
    }
}
