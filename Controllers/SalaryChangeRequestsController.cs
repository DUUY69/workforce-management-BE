using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkforceManagement.Api.Models;
using WorkforceManagement.Api.Models.Employee;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController, Authorize(Roles = "Admin,Manager"), Route("api/salary-change-requests")]
public class SalaryChangeRequestsController(SalaryChangeRequestService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(string? status, int? storeId, int? employeeId, int page = 1, int pageSize = 20) =>
        Ok(ApiResponse<object>.Ok(await service.ListAsync(User, status, storeId, employeeId, page, pageSize)));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => Ok(ApiResponse<SalaryChangeRequestDto>.Ok(await service.GetAsync(User, id)));

    [HttpPost("/api/employees/{employeeId:int}/salary-change-requests"), Authorize(Roles = "Manager")]
    public async Task<IActionResult> Create(int employeeId, CreateSalaryChangeRequestDto dto)
    {
        var row = await service.CreateAsync(User, employeeId, dto);
        return Ok(ApiResponse<SalaryChangeRequestDto>.Ok(await service.GetAsync(User, row.Id), "Đã gửi đề xuất, chờ Admin duyệt."));
    }

    [HttpGet("/api/employees/{employeeId:int}/salary-change-requests")]
    public async Task<IActionResult> History(int employeeId, int page = 1, int pageSize = 20) =>
        Ok(ApiResponse<object>.Ok(await service.ListAsync(User, null, null, employeeId, page, pageSize)));

    [HttpPost("{id:int}/approve"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Approve(int id) => Ok(ApiResponse<SalaryChangeRequestDto>.Ok(await service.ReviewAsync(User, id, true, null), "Đã duyệt đề xuất."));

    [HttpPost("{id:int}/reject"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Reject(int id, ReviewSalaryChangeRequestDto dto) => Ok(ApiResponse<SalaryChangeRequestDto>.Ok(await service.ReviewAsync(User, id, false, dto.Reason), "Đã từ chối đề xuất."));
}
