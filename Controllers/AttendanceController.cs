using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Middleware;
using WorkforceManagement.Api.Models;
using WorkforceManagement.Api.Models.Attendance;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize]
public class AttendanceController : ControllerBase
{
	private readonly AppDbContext _db;

	private readonly IConfiguration _config;

	private int CurrentUserId => int.Parse(base.User.FindFirstValue("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier") ?? "0");

	private string Role => base.User.FindFirstValue("http://schemas.microsoft.com/ws/2008/06/identity/claims/role") ?? "";

	private int? EmployeeId
	{
		get
		{
			string s = base.User.FindFirstValue("employeeId");
			if (!int.TryParse(s, out var result) || result <= 0)
			{
				return null;
			}
			return result;
		}
	}

	public AttendanceController(AppDbContext db, IConfiguration config)
	{
		_db = db;
		_config = config;
	}

	[HttpGet]
	public async Task<IActionResult> GetAll([FromQuery] int? storeId, [FromQuery] int? employeeId, [FromQuery] string? dateFrom, [FromQuery] string? dateTo, [FromQuery] bool? flaggedOnly, [FromQuery] string? reviewStatus)
	{
		IQueryable<Attendance> q = _db.Attendances.Include((Attendance a) => a.Employee).Include((Attendance a) => a.Store).AsQueryable();
		if (Role == "Employee")
		{
			if (!EmployeeId.HasValue)
			{
				return Ok(ApiResponse<List<AttendanceDto>>.Ok(new List<AttendanceDto>()));
			}
			q = q.Where((Attendance a) => a.EmployeeId == EmployeeId.Value);
		}
		else
		{
			UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
			List<int> managedStoreIds = await userStoreScope.GetManagedStoreIdsAsync();
			if (managedStoreIds != null)
			{
				if (managedStoreIds.Count == 0)
				{
					return Ok(ApiResponse<List<AttendanceDto>>.Ok(new List<AttendanceDto>()));
				}
				if (storeId.HasValue && !managedStoreIds.Contains(storeId.Value))
				{
					return StatusCode(403, ApiResponse.Fail("Không có quyền xem cửa hàng này."));
				}
				q = q.Where((Attendance a) => managedStoreIds.Contains(a.StoreId));
			}
			if (employeeId.HasValue)
			{
				q = q.Where((Attendance a) => a.EmployeeId == ((int?)employeeId).Value);
			}
			if (storeId.HasValue)
			{
				q = q.Where((Attendance a) => a.StoreId == ((int?)storeId).Value);
			}
			if (flaggedOnly == true)
			{
				q = q.Where((Attendance a) => a.FlaggedForReview);
			}
		}
		if (!string.IsNullOrWhiteSpace(reviewStatus))
		{
			q = q.Where((Attendance a) => a.ReviewStatus == reviewStatus);
		}
		if (DateOnly.TryParse(dateFrom, out var df))
		{
			q = q.Where((Attendance a) => a.WorkDate >= df);
		}
		if (DateOnly.TryParse(dateTo, out var dt))
		{
			q = q.Where((Attendance a) => a.WorkDate <= dt);
		}
		List<Attendance> list = await (from a in q
			orderby a.WorkDate descending, a.CheckIn descending
			select a).ToListAsync();
		List<AttendanceDto> dtos = new List<AttendanceDto>();
		foreach (Attendance item in list)
		{
			List<AttendanceDto> list2 = dtos;
			list2.Add(await MapDtoAsync(item));
		}
		return Ok(ApiResponse<List<AttendanceDto>>.Ok(dtos));
	}

	[HttpGet("store-alerts")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetStoreAlerts([FromQuery] int year, [FromQuery] int month)
	{
		bool flag = ((month < 1 || month > 12) ? true : false);
		if (flag || year < 2000)
		{
			return BadRequest(ApiResponse.Fail("Tháng/năm không hợp lệ."));
		}
		DateOnly dateFrom = new DateOnly(year, month, 1);
		DateOnly dateTo = dateFrom.AddMonths(1).AddDays(-1);
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		List<int> managedStoreIds = await userStoreScope.GetManagedStoreIdsAsync();
		IQueryable<Store> source = _db.Stores.Where((Store s) => s.IsActive);
		if (managedStoreIds != null)
		{
			if (managedStoreIds.Count == 0)
			{
				return Ok(ApiResponse<List<StoreAttendanceAlertDto>>.Ok(new List<StoreAttendanceAlertDto>()));
			}
			source = source.Where((Store s) => managedStoreIds.Contains(s.Id));
		}
		List<Store> stores = await source.OrderBy((Store s) => s.Name).ToListAsync();
		HashSet<int> storeIdSet = stores.Select((Store s) => s.Id).ToHashSet();
		var statMap = (await (from a in _db.Attendances
			where a.WorkDate >= dateFrom && a.WorkDate <= dateTo && storeIdSet.Contains(a.StoreId)
			group a by a.StoreId into g
			select new
			{
				StoreId = g.Key,
				FlaggedCount = g.Count((Attendance x) => x.FlaggedForReview),
				TotalEditCount = g.Sum((Attendance x) => x.EditCount),
				TotalRecords = g.Count()
			}).ToListAsync()).ToDictionary(x => x.StoreId);
		List<StoreAttendanceAlertDto> data = (from x in stores.Select(delegate(Store s)
			{
				statMap.TryGetValue(s.Id, out var value);
				int num = value?.FlaggedCount ?? 0;
				int num2 = value?.TotalEditCount ?? 0;
				var (alertLevel, alertLabel) = ClassifyStoreAlert(num, num2);
				return new StoreAttendanceAlertDto
				{
					StoreId = s.Id,
					StoreName = s.Name,
					FlaggedCount = num,
					TotalEditCount = num2,
					TotalRecords = (value?.TotalRecords ?? 0),
					AlertLevel = alertLevel,
					AlertLabel = alertLabel
				};
			})
			orderby x.AlertLevel == "problem" descending, x.AlertLevel == "warning" descending, x.FlaggedCount descending, x.TotalEditCount descending, x.StoreName
			select x).ToList();
		return Ok(ApiResponse<List<StoreAttendanceAlertDto>>.Ok(data));
	}

	private static (string Level, string Label) ClassifyStoreAlert(int flagged, int edits)
	{
		if (flagged >= 3 || edits >= 8)
		{
			return (Level: "problem", Label: "Cần kiểm tra");
		}
		if (flagged >= 1 || edits >= 3)
		{
			return (Level: "warning", Label: "Theo dõi");
		}
		return (Level: "ok", Label: "Ổn");
	}

	[HttpGet("my-today")]
	[Authorize(Roles = "Employee,Manager")]
	public async Task<IActionResult> GetMyToday([FromQuery] string? workDate)
	{
		return await GetMyDayInternal(workDate);
	}

	[HttpGet("manager-day-board")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetManagerDayBoard([FromQuery] string workDate, [FromQuery] int? storeId)
	{
		if (!DateOnly.TryParse(workDate, out var wd))
		{
			return BadRequest(ApiResponse.Fail("workDate không hợp lệ."));
		}
		UserStoreScope scope = new UserStoreScope(_db, base.User);
		List<int> managedStoreIds = await scope.GetManagedStoreIdsAsync();
		if (managedStoreIds != null && managedStoreIds.Count == 0)
		{
			return Ok(ApiResponse<List<ManagerDayBoardItemDto>>.Ok(new List<ManagerDayBoardItemDto>()));
		}
		IQueryable<ShiftRegistration> shiftQ = from r in _db.ShiftRegistrations.Include((ShiftRegistration r) => r.Employee).Include((ShiftRegistration r) => r.Store)
			where r.WorkDate == wd && r.Status == "Approved"
			select r;
		if (Role == "Manager")
		{
			shiftQ = shiftQ.Where((ShiftRegistration r) => r.Employee != null && r.Employee.IsActive);
		}
		if (managedStoreIds != null)
		{
			shiftQ = shiftQ.Where((ShiftRegistration r) => managedStoreIds.Contains(r.StoreId));
		}
		if (storeId.HasValue)
		{
			if (!(await scope.IsStoreFilterAllowedAsync(storeId)))
			{
				return StatusCode(403, ApiResponse.Fail("Không có quyền xem cửa hàng này."));
			}
			shiftQ = shiftQ.Where((ShiftRegistration r) => r.StoreId == ((int?)storeId).Value);
		}
		List<ShiftRegistration> shifts = await (from r in shiftQ
			orderby r.StoreId, r.StartTime
			select r).ToListAsync();
		List<Attendance> attendances = await _db.Attendances.Where((Attendance a) => a.WorkDate == wd).ToListAsync();
		IQueryable<AttendanceAdjustmentRequest> pendingAdjQ = _db.AttendanceAdjustmentRequests.AsNoTracking()
			.Where(r => r.WorkDate == wd && r.Status == "Pending");
		if (managedStoreIds != null)
		{
			pendingAdjQ = pendingAdjQ.Where(r => managedStoreIds.Contains(r.StoreId));
		}
		if (storeId.HasValue)
		{
			pendingAdjQ = pendingAdjQ.Where(r => r.StoreId == storeId.Value);
		}
		List<AttendanceAdjustmentRequest> pendingAdjustments = await pendingAdjQ
			.OrderByDescending(r => r.Id)
			.ToListAsync();
		List<ManagerDayBoardItemDto> list = new List<ManagerDayBoardItemDto>();
		foreach (IGrouping<(int, int), ShiftRegistration> item3 in from s in shifts
			group s by (EmployeeId: s.EmployeeId, StoreId: s.StoreId))
		{
			List<ShiftRegistration> list2 = item3.OrderBy((ShiftRegistration r) => r.StartTime).ToList();
			List<ShiftBlockMerge.Block> list3 = ShiftBlockMerge.MergeAdjacent(list2);
			foreach (ShiftBlockMerge.Block block in list3)
			{
				ShiftRegistration shiftRegistration = list2.First((ShiftRegistration r) => r.Id == block.FirstRegistrationId);
				Attendance attendance = AttendanceLookup.FindForRegistration(attendances, list3, shiftRegistration);
				AttendanceAdjustmentRequest? pendingAdj = attendance != null
					? pendingAdjustments.FirstOrDefault(r => r.AttendanceId == attendance.Id)
					: pendingAdjustments.FirstOrDefault(r =>
						r.RequestType == "ManualRecord"
						&& r.EmployeeId == shiftRegistration.EmployeeId
						&& r.StoreId == block.StoreId
						&& r.ShiftRegistrationId.HasValue
						&& block.RegistrationIds.Contains(r.ShiftRegistrationId.Value));
				ManagerDayBoardItemDto managerDayBoardItemDto = new ManagerDayBoardItemDto
				{
					ShiftRegistrationId = block.FirstRegistrationId,
					EmployeeId = shiftRegistration.EmployeeId,
					EmployeeName = (shiftRegistration.Employee?.FullName ?? ""),
					EmployeeCode = (shiftRegistration.Employee?.EmployeeCode ?? ""),
					StoreId = block.StoreId,
					StoreName = (shiftRegistration.Store?.Name ?? ""),
					WorkDate = block.WorkDate.ToString("yyyy-MM-dd"),
					ScheduledStart = block.StartTime.ToString("HH:mm"),
					ScheduledEnd = block.EndTime.ToString("HH:mm"),
					ScheduledHours = AttendanceRules.CalcWorkedHours(block.StartTime, block.EndTime),
					AttendanceId = attendance?.Id,
					PendingAdjustmentRequestId = pendingAdj?.Id,
					PendingAdjustmentType = pendingAdj?.RequestType,
					PendingAdjustmentCheckIn = pendingAdj?.ProposedCheckIn.ToString("HH:mm"),
					PendingAdjustmentCheckOut = pendingAdj?.ProposedCheckOut.ToString("HH:mm")
				};
				if (attendance == null)
				{
					managerDayBoardItemDto.PunchStatus = "None";
					managerDayBoardItemDto.PunchStatusLabel = "Chưa chấm";
				}
				else
				{
					managerDayBoardItemDto.ActualCheckIn = attendance.ActualCheckIn?.ToString("HH:mm");
					managerDayBoardItemDto.ActualCheckOut = attendance.ActualCheckOut?.ToString("HH:mm");
					ManagerDayBoardItemDto managerDayBoardItemDto2 = managerDayBoardItemDto;
					string reviewStatus = attendance.ReviewStatus;
					string punchStatus;
					if (reviewStatus == "Open")
					{
						punchStatus = "Open";
					}
					else
					{
						string text = reviewStatus;
						if (text == "PendingReview")
						{
							punchStatus = "PendingReview";
						}
						else
						{
							string text2 = reviewStatus;
							punchStatus = ((!(text2 == "Confirmed") || !(attendance.Status == "Absent")) ? "Confirmed" : "Absent");
						}
					}
					managerDayBoardItemDto2.PunchStatus = punchStatus;
					ManagerDayBoardItemDto managerDayBoardItemDto3 = managerDayBoardItemDto;
					string reviewStatus2 = attendance.ReviewStatus;
					if (reviewStatus2 == "Open")
					{
						punchStatus = "Đang làm";
					}
					else
					{
						string text3 = reviewStatus2;
						if (text3 == "PendingReview")
						{
							punchStatus = "Chờ duyệt";
						}
						else
						{
							string text4 = reviewStatus2;
							punchStatus = ((!(text4 == "Confirmed") || !(attendance.Status == "Absent")) ? "Đã duyệt" : "Vắng");
						}
					}
					managerDayBoardItemDto3.PunchStatusLabel = punchStatus;
					if (attendance.ActualCheckIn.HasValue && attendance.ActualCheckOut.HasValue)
					{
						(TimeOnly CheckIn, TimeOnly CheckOut) tuple = AttendanceRules.ResolveFinalTimes(block.StartTime, block.EndTime, attendance.ActualCheckIn.Value, attendance.ActualCheckOut.Value);
						TimeOnly item = tuple.CheckIn;
						TimeOnly item2 = tuple.CheckOut;
						managerDayBoardItemDto.SuggestedCheckIn = item.ToString("HH:mm");
						managerDayBoardItemDto.SuggestedCheckOut = item2.ToString("HH:mm");
						managerDayBoardItemDto.SuggestedHours = AttendanceRules.CalcWorkedHours(item, item2);
					}
					if (attendance.ReviewStatus == "Confirmed")
					{
						managerDayBoardItemDto.ConfirmedCheckIn = attendance.CheckIn.ToString("HH:mm");
						managerDayBoardItemDto.ConfirmedCheckOut = attendance.CheckOut?.ToString("HH:mm");
						if (attendance.Status == "Worked")
						{
							managerDayBoardItemDto.ConfirmedHours = attendance.WorkedHours;
						}
					}
				}
				list.Add(managerDayBoardItemDto);
			}
		}
		list = (from i in list
			orderby i.StoreName, i.EmployeeName, i.ScheduledStart
			select i).ToList();
		return Ok(ApiResponse<List<ManagerDayBoardItemDto>>.Ok(list));
	}

	[HttpPost("end-of-day-confirm")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> EndOfDayConfirm([FromBody] EndOfDayConfirmDto dto)
	{
		if (!DateOnly.TryParse(dto.WorkDate, out var wd))
		{
			return BadRequest(ApiResponse.Fail("workDate không hợp lệ."));
		}
		UserStoreScope scope = new UserStoreScope(_db, base.User);
		IQueryable<Attendance> q = from a in _db.Attendances.Include((Attendance a) => a.Employee).Include((Attendance a) => a.Store)
			where a.WorkDate == wd && a.ReviewStatus == "PendingReview"
			select a;
		if (dto.StoreId.HasValue)
		{
			if (!(await scope.CanAccessStoreAsync(dto.StoreId.Value)))
			{
				return StatusCode(403, ApiResponse.Fail("Không có quyền."));
			}
			q = q.Where((Attendance a) => a.StoreId == dto.StoreId.Value);
		}
		else
		{
			List<int> ids = await scope.GetManagedStoreIdsAsync();
			if (ids != null)
			{
				if (ids.Count == 0)
				{
					return Ok(ApiResponse<object>.Ok(new
					{
						confirmed = 0
					}, "Không có ca chờ duyệt."));
				}
				q = q.Where((Attendance a) => ids.Contains(a.StoreId));
			}
		}
		List<Attendance> pending = await q.ToListAsync();
		int confirmed = 0;
		foreach (Attendance att in pending)
		{
			if (await scope.CanAccessStoreAsync(att.StoreId) && (await ApplyManagerConfirmAsync(att, new ManagerConfirmAttendanceDto
			{
				Note = dto.Note
			}, trackEdit: false, allowTimeOverride: false)).Item1)
			{
				confirmed++;
			}
		}
		return Ok(ApiResponse<object>.Ok(new
		{
			confirmed = confirmed,
			total = pending.Count
		}, (confirmed > 0) ? $"Đã xác nhận {confirmed} ca." : "Không có ca chờ duyệt."));
	}

	[HttpPost("mark-absent-shift/{shiftRegistrationId:int}")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> MarkAbsentFromShift(int shiftRegistrationId, [FromBody] MarkAbsentDto? dto)
	{
		ShiftRegistration reg = await _db.ShiftRegistrations.Include((ShiftRegistration r) => r.Employee).Include((ShiftRegistration r) => r.Store).FirstOrDefaultAsync((ShiftRegistration r) => r.Id == shiftRegistrationId);
		if (reg == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy ca."));
		}
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(reg.StoreId)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền."));
		}
		if (await AttendanceLookup.HasAttendanceForRegistrationAsync(_db, reg))
		{
			return BadRequest(ApiResponse.Fail("Đã có bản ghi chấm công cho khối ca này."));
		}
		Attendance attendance = new Attendance
		{
			EmployeeId = reg.EmployeeId,
			StoreId = reg.StoreId,
			WorkDate = reg.WorkDate,
			ShiftRegistrationId = reg.Id,
			CheckIn = new TimeOnly(0, 0),
			CheckOut = new TimeOnly(0, 1),
			Status = "Absent",
			ReviewStatus = "Confirmed",
			Note = (dto?.Note ?? "QL xác nhận vắng cuối ngày"),
			CreatedBy = CurrentUserId
		};
		_db.Attendances.Add(attendance);
		await _db.SaveChangesAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Employee).LoadAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Store).LoadAsync();
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(attendance), "Đã ghi vắng."));
	}

	[HttpPost("manager-record-shift")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> ManagerRecordShift([FromBody] ManagerRecordShiftDto dto)
	{
		ShiftRegistration reg = await _db.ShiftRegistrations.Include((ShiftRegistration r) => r.Employee).Include((ShiftRegistration r) => r.Store).FirstOrDefaultAsync((ShiftRegistration r) => r.Id == dto.ShiftRegistrationId);
		if (reg == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy ca."));
		}
		if (reg.Status != "Approved")
		{
			return BadRequest(ApiResponse.Fail("Chỉ chấm hộ cho ca đã duyệt."));
		}
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(reg.StoreId)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền."));
		}
		if (reg.WorkDate > DateOnly.FromDateTime(DateTime.Today))
		{
			return BadRequest(ApiResponse.Fail("Không thể chấm công cho ngày tương lai."));
		}
		if (!TimeOnly.TryParse(dto.CheckIn, out var actualIn) || !TimeOnly.TryParse(dto.CheckOut, out var actualOut))
		{
			return BadRequest(ApiResponse.Fail("Giờ không hợp lệ (HH:mm)."));
		}
		if (actualOut <= actualIn)
		{
			return BadRequest(ApiResponse.Fail("Giờ ra phải sau giờ vào."));
		}
		List<ShiftBlockMerge.Block> blocks = ShiftBlockMerge.MergeAdjacent(await (from r in _db.ShiftRegistrations.AsNoTracking()
			where r.EmployeeId == reg.EmployeeId && r.StoreId == reg.StoreId && r.WorkDate == reg.WorkDate && r.Status == "Approved"
			orderby r.StartTime
			select r).ToListAsync());
		ShiftBlockMerge.Block block = ShiftBlockMerge.FindBlockContaining(blocks, reg.Id);
		if (block == null)
		{
			return BadRequest(ApiResponse.Fail("Không tìm thấy khối ca."));
		}
		if (await AttendanceLookup.HasAttendanceForBlockAsync(_db, reg.EmployeeId, reg.WorkDate, block))
		{
			return BadRequest(ApiResponse.Fail("Đã có bản ghi chấm công cho khối ca này."));
		}
		(TimeOnly CheckIn, TimeOnly CheckOut) tuple = AttendanceRules.ResolveFinalTimes(block.StartTime, block.EndTime, actualIn, actualOut);
		TimeOnly item = tuple.CheckIn;
		TimeOnly item2 = tuple.CheckOut;
		if (await _db.Attendances.AsNoTracking().AnyAsync(a =>
			a.EmployeeId == reg.EmployeeId
			&& a.StoreId == reg.StoreId
			&& a.WorkDate == reg.WorkDate
			&& a.Status == "Worked"
			&& a.CheckOut != null
			&& a.CheckIn < item2
			&& a.CheckOut.Value > item))
		{
			return Conflict(ApiResponse.Fail("Khung giờ chấm công bị trùng với ca đã chấm khác trong ngày."));
		}
		decimal standardHours = AttendanceRules.CalcWorkedHours(block.StartTime, block.EndTime);
		Attendance attendance = new Attendance
		{
			EmployeeId = reg.EmployeeId,
			StoreId = reg.StoreId,
			WorkDate = reg.WorkDate,
			ShiftRegistrationId = block.FirstRegistrationId,
			ActualCheckIn = actualIn,
			ActualCheckOut = actualOut,
			Note = (string.IsNullOrWhiteSpace(dto.Note) ? "QL chấm hộ (NV quên bấm)" : dto.Note),
			CreatedBy = CurrentUserId
		};
		AttendanceRules.ApplyWorkedTimes(attendance, item, item2, standardHours);
		attendance.ReviewStatus = "Confirmed";
		_db.Attendances.Add(attendance);
		await _db.SaveChangesAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Employee).LoadAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Store).LoadAsync();
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(attendance), "Đã chấm hộ và xác nhận giờ."));
	}

	private async Task<IActionResult> GetMyDayInternal(string? workDate)
	{
		if (!EmployeeId.HasValue)
		{
			return Ok(ApiResponse<object>.Ok(null));
		}
		DateOnly result;
		DateOnly day = (DateOnly.TryParse(workDate, out result) ? result : DateOnly.FromDateTime(DateTime.Now));
		List<ShiftBlockMerge.Block> blocks = ShiftBlockMerge.MergeAdjacent(await (from r in _db.ShiftRegistrations.Include((ShiftRegistration r) => r.Store)
			where r.EmployeeId == EmployeeId.Value && r.WorkDate == day && r.Status == "Approved"
			orderby r.StartTime
			select r).ToListAsync());
		List<Attendance> list = await (from a in _db.Attendances.Include((Attendance a) => a.Employee).Include((Attendance a) => a.Store)
			where a.EmployeeId == EmployeeId.Value && a.WorkDate == day
			orderby a.Id descending
			select a).ToListAsync();
		List<AttendanceDto> attendanceDtos = new List<AttendanceDto>();
		foreach (Attendance item in list)
		{
			List<AttendanceDto> list2 = attendanceDtos;
			list2.Add(await MapDtoAsync(item));
		}
		AttendanceDto attendanceDto = attendanceDtos.FirstOrDefault((AttendanceDto a) => a.ReviewStatus == "Open");
		return Ok(ApiResponse<object>.Ok(new
		{
			workDate = day.ToString("yyyy-MM-dd"),
			shifts = blocks.Select((ShiftBlockMerge.Block b) => new
			{
				id = b.FirstRegistrationId,
				registrationIds = b.RegistrationIds,
				storeId = b.StoreId,
				storeName = b.StoreName,
				workDate = b.WorkDate.ToString("yyyy-MM-dd"),
				startTime = b.StartTime.ToString("HH:mm"),
				endTime = b.EndTime.ToString("HH:mm"),
				shiftTime = $"{b.StartTime:HH:mm}–{b.EndTime:HH:mm}"
			}),
			attendances = attendanceDtos,
			attendance = (attendanceDto ?? attendanceDtos.FirstOrDefault())
		}));
	}

	[HttpGet("pending-review")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetPendingReview([FromQuery] int? storeId, [FromQuery] string? workDate)
	{
		UserStoreScope scope = new UserStoreScope(_db, base.User);
		List<int> managedStoreIds = await scope.GetManagedStoreIdsAsync();
		if (managedStoreIds != null && managedStoreIds.Count == 0)
		{
			return Ok(ApiResponse<List<AttendanceDto>>.Ok(new List<AttendanceDto>()));
		}
		IQueryable<Attendance> q = from a in _db.Attendances.Include((Attendance a) => a.Employee).Include((Attendance a) => a.Store)
			where a.ReviewStatus == "PendingReview"
			select a;
		if (Role == "Manager")
		{
			q = q.Where((Attendance a) => a.Employee != null && a.Employee.IsActive);
		}
		if (managedStoreIds != null)
		{
			q = q.Where((Attendance a) => managedStoreIds.Contains(a.StoreId));
		}
		if (storeId.HasValue)
		{
			if (!(await scope.IsStoreFilterAllowedAsync(storeId)))
			{
				return StatusCode(403, ApiResponse.Fail("Không có quyền xem cửa hàng này."));
			}
			q = q.Where((Attendance a) => a.StoreId == ((int?)storeId).Value);
		}
		if (DateOnly.TryParse(workDate, out var wd))
		{
			q = q.Where((Attendance a) => a.WorkDate == wd);
		}
		List<Attendance> list = await (from a in q
			orderby a.WorkDate, a.StoreId
			select a).ToListAsync();
		List<AttendanceDto> dtos = new List<AttendanceDto>();
		foreach (Attendance item in list)
		{
			List<AttendanceDto> list2 = dtos;
			list2.Add(await MapDtoAsync(item));
		}
		return Ok(ApiResponse<List<AttendanceDto>>.Ok(dtos));
	}

	[HttpGet("today-open")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetTodayOpen([FromQuery] int? storeId, [FromQuery] int? employeeId)
	{
		if (!employeeId.HasValue)
		{
			return Ok(ApiResponse<AttendanceDto>.Ok(null));
		}
		DateOnly today = DateOnly.FromDateTime(DateTime.Now);
		IQueryable<Attendance> source = from a in _db.Attendances.Include((Attendance a) => a.Employee).Include((Attendance a) => a.Store)
			where a.EmployeeId == ((int?)employeeId).Value && a.WorkDate == today && a.CheckOut == null && a.Status == "Worked"
			select a;
		if (storeId.HasValue)
		{
			source = source.Where((Attendance a) => a.StoreId == ((int?)storeId).Value);
		}
		Attendance attendance = await source.OrderByDescending((Attendance a) => a.Id).FirstOrDefaultAsync();
		if (attendance == null)
		{
			return Ok(ApiResponse<AttendanceDto>.Ok(null));
		}
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(attendance)));
	}

	[HttpGet("work-context")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetWorkContext([FromQuery] int employeeId, [FromQuery] int storeId, [FromQuery] string workDate)
	{
		if (!DateOnly.TryParse(workDate, out var result))
		{
			return BadRequest(ApiResponse.Fail("workDate không hợp lệ."));
		}
		try
		{
			var (standardHours, overtimeRateMultiplier, text) = await AttendanceRules.GetWorkContextAsync(_db, employeeId, storeId, result);
			return Ok(ApiResponse<object>.Ok(new
			{
				standardHours = standardHours,
				overtimeRateMultiplier = overtimeRateMultiplier,
				shiftName = text,
				source = ((text != null) ? "shift_registration" : "store_settings")
			}));
		}
		catch (InvalidOperationException ex)
		{
			return BadRequest(ApiResponse.Fail(ex.Message));
		}
	}

	[HttpGet("summary")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> GetSummary([FromQuery] int? storeId, [FromQuery] int month, [FromQuery] int year)
	{
		UserStoreScope scope = new UserStoreScope(_db, base.User);
		List<int> managedStoreIds = await scope.GetManagedStoreIdsAsync();
		if (managedStoreIds != null && managedStoreIds.Count == 0)
		{
			return Ok(ApiResponse<List<AttendanceSummaryDto>>.Ok(new List<AttendanceSummaryDto>()));
		}
		bool hasValue = storeId.HasValue;
		bool flag = hasValue;
		if (flag)
		{
			flag = !(await scope.IsStoreFilterAllowedAsync(storeId));
		}
		if (flag)
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền xem cửa hàng này."));
		}
		DateOnly dateFrom = new DateOnly(year, month, 1);
		DateOnly dateTo = dateFrom.AddMonths(1).AddDays(-1);
		IQueryable<Attendance> source = from a in _db.Attendances.Include((Attendance a) => a.Employee)
			where a.WorkDate >= dateFrom && a.WorkDate <= dateTo && a.Status == "Worked" && a.ReviewStatus == "Confirmed" && a.CheckOut != null
			select a;
		if (managedStoreIds != null)
		{
			source = source.Where((Attendance a) => managedStoreIds.Contains(a.StoreId));
		}
		if (storeId.HasValue)
		{
			source = source.Where((Attendance a) => a.StoreId == ((int?)storeId).Value);
		}
		List<AttendanceSummaryDto> data = (from a in await source.ToListAsync()
			group a by a.EmployeeId into g
			select new AttendanceSummaryDto
			{
				EmployeeId = g.Key,
				EmployeeName = (g.First().Employee?.FullName ?? ""),
				EmployeeCode = (g.First().Employee?.EmployeeCode ?? ""),
				WorkedDays = g.Select((Attendance a) => a.WorkDate).Distinct().Count(),
				WorkedHours = g.Sum((Attendance a) => a.WorkedHours),
				OvertimeHours = g.Sum((Attendance a) => a.OvertimeHours)
			} into s
			orderby s.EmployeeName
			select s).ToList();
		return Ok(ApiResponse<List<AttendanceSummaryDto>>.Ok(data));
	}

	[HttpPost("confirm-shift")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> ConfirmShift([FromBody] ConfirmShiftAttendanceDto dto)
	{
		ShiftRegistration reg = await _db.ShiftRegistrations.Include((ShiftRegistration r) => r.Employee).Include((ShiftRegistration r) => r.Store).FirstOrDefaultAsync((ShiftRegistration r) => r.Id == dto.ShiftRegistrationId);
		if (reg == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy đăng ký ca."));
		}
		if (reg.Status != "Approved")
		{
			return BadRequest(ApiResponse.Fail("Chỉ xác nhận chấm công cho ca đã duyệt."));
		}
		UserStoreScope scope = new UserStoreScope(_db, base.User);
		bool flag = !(await scope.CanAccessStoreAsync(reg.StoreId));
		bool flag2 = flag;
		if (!flag2)
		{
			flag2 = !(await scope.CanAccessEmployeeAsync(reg.EmployeeId));
		}
		if (flag2)
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền thao tác cửa hàng/nhân viên này."));
		}
		if (reg.WorkDate > DateOnly.FromDateTime(DateTime.Today))
		{
			return BadRequest(ApiResponse.Fail("Không thể chấm công cho ngày tương lai."));
		}
		if (await AttendanceLookup.HasAttendanceForRegistrationAsync(_db, reg))
		{
			return BadRequest(ApiResponse.Fail("Đã chấm công cho khối ca này."));
		}
		Attendance attendance;
		if (dto.Worked)
		{
			decimal standardHours = await AttendanceRules.GetStandardHoursAsync(_db, reg.EmployeeId, reg.StoreId, reg.WorkDate, reg.Id);
			attendance = new Attendance
			{
				EmployeeId = reg.EmployeeId,
				StoreId = reg.StoreId,
				WorkDate = reg.WorkDate,
				CreatedBy = CurrentUserId
			};
			AttendanceRules.ApplyWorkedTimes(attendance, reg.StartTime, reg.EndTime, standardHours);
			attendance.ShiftRegistrationId = reg.Id;
			attendance.ReviewStatus = "Confirmed";
		}
		else
		{
			attendance = new Attendance
			{
				EmployeeId = reg.EmployeeId,
				StoreId = reg.StoreId,
				WorkDate = reg.WorkDate,
				ShiftRegistrationId = reg.Id,
				CheckIn = new TimeOnly(0, 0),
				CheckOut = new TimeOnly(0, 1),
				Status = "Absent",
				OvertimeHours = 0m,
				CreatedBy = CurrentUserId
			};
		}
		_db.Attendances.Add(attendance);
		await _db.SaveChangesAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Employee).LoadAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Store).LoadAsync();
		return Ok(ApiResponse<AttendanceDto>.Ok(message: dto.Worked ? "Đã xác nhận đi làm." : "Đã xác nhận không đi làm.", data: await MapDtoAsync(attendance)));
	}

	[HttpPost("check-in")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> CheckIn([FromBody] CheckInDto dto)
	{
		return BadRequest(ApiResponse.Fail("Tính năng tự bấm vào ca cũ đã ngừng hỗ trợ. Vui lòng tải lại trang (F5) và quét mã QR tại máy POS quán để vào ca."));
	}

	private async Task<IActionResult> CheckInInternalAsync(CheckInDto dto)
	{
		if (!EmployeeId.HasValue)
		{
			return StatusCode(403, ApiResponse.Fail("Tài khoản chưa liên kết nhân viên."));
		}
		DateOnly result;
		DateOnly workDate = (DateOnly.TryParse(dto.WorkDate, out result) ? result : DateOnly.FromDateTime(DateTime.Now));
		if (workDate > DateOnly.FromDateTime(DateTime.Today))
		{
			return BadRequest(ApiResponse.Fail("Không thể chấm công cho ngày tương lai."));
		}
		List<ShiftRegistration> list = await (from r in _db.ShiftRegistrations.Include((ShiftRegistration r) => r.Store)
			where r.EmployeeId == EmployeeId.Value && r.WorkDate == workDate && r.Status == "Approved"
			orderby r.StartTime
			select r).ToListAsync();
		if (list.Count == 0)
		{
			return BadRequest(ApiResponse.Fail("Không có ca đã duyệt hôm nay. Đăng ký ca và chờ quản lý duyệt trước."));
		}
		List<ShiftBlockMerge.Block> list2 = ShiftBlockMerge.MergeAdjacent(list);
		if (dto.StoreId.HasValue)
		{
			list2 = list2.Where((ShiftBlockMerge.Block b) => b.StoreId == dto.StoreId.Value).ToList();
		}
		if (list2.Count == 0)
		{
			return BadRequest(ApiResponse.Fail("Không có ca đã duyệt tại cửa hàng này."));
		}
		if (list2.Count > 1 && !dto.ShiftRegistrationId.HasValue)
		{
			return BadRequest(ApiResponse.Fail("Bạn có nhiều khối ca hôm nay — chọn ca để bắt đầu."));
		}
		ShiftBlockMerge.Block block = (dto.ShiftRegistrationId.HasValue ? ShiftBlockMerge.FindBlockContaining(list2, dto.ShiftRegistrationId.Value) : list2[0]);
		if (block == null)
		{
			return BadRequest(ApiResponse.Fail("Không tìm thấy ca tương ứng."));
		}
		if (await _db.Attendances.AnyAsync((Attendance a) => a.EmployeeId == EmployeeId.Value && a.WorkDate == workDate && a.ReviewStatus == "Open"))
		{
			return BadRequest(ApiResponse.Fail("Bạn đang trong ca — bấm Kết thúc trước khi vào ca mới."));
		}
		if (await AttendanceLookup.HasAttendanceForBlockAsync(_db, EmployeeId.Value, workDate, block))
		{
			return BadRequest(ApiResponse.Fail("Đã chấm công cho khối ca này hôm nay."));
		}
		TimeOnly value = TimeOnly.FromDateTime(DateTime.Now);
		Attendance attendance = new Attendance
		{
			EmployeeId = EmployeeId.Value,
			StoreId = block.StoreId,
			WorkDate = workDate,
			ShiftRegistrationId = block.FirstRegistrationId,
			ActualCheckIn = value,
			CheckIn = block.StartTime,
			CheckOut = null,
			Status = "Worked",
			ReviewStatus = "Open",
			CreatedBy = CurrentUserId
		};
		_db.Attendances.Add(attendance);
		await _db.SaveChangesAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Employee).LoadAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Store).LoadAsync();
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(attendance), "Đã bắt đầu ca."));
	}

	[HttpGet("pos-qr")]
	[AllowAnonymous]
	public async Task<IActionResult> GetPosQr([FromQuery] string? storeKey)
	{
		string key = !string.IsNullOrWhiteSpace(storeKey)
			? storeKey.Trim()
			: (Request.Headers["X-Store-Key"].FirstOrDefault()?.Trim() ?? "");
		if (string.IsNullOrEmpty(key))
		{
			return Unauthorized(ApiResponse.Fail("Thiếu mã Store Key (qua header X-Store-Key hoặc query ?storeKey=...)."));
		}

		var store = await _db.Stores.FirstOrDefaultAsync(s => s.QrSecretKey == key && s.IsActive);
		if (store == null)
		{
			return NotFound(ApiResponse.Fail("Store Key không hợp lệ hoặc cửa hàng đã ngừng hoạt động."));
		}

		long timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		string rawData = $"WFQR|{store.Id}|{timestamp}";
		string secret = store.QrSecretKey!;
		byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(rawData));
		string signature = Convert.ToHexString(hash)[..16].ToLowerInvariant();
		string qrToken = $"{rawData}|{signature}";

		return Ok(ApiResponse<object>.Ok(new
		{
			qrToken,
			storeId = store.Id,
			storeName = store.Name,
			expiresInSeconds = 5,
			serverTime = timestamp
		}, "Mã QR chấm công hợp lệ."));
	}

	[HttpPost("qr-punch")]
	[Authorize(Roles = "Employee,Manager,Admin")]
	public async Task<IActionResult> QrPunch([FromBody] QrPunchDto dto)
	{
		try
		{
			return await QrPunchInternalAsync(dto);
		}
		catch (DbUpdateException ex)
		{
			return BadRequest(ApiResponse.Fail(MapAttendanceDbError(ex)));
		}
	}

	private async Task<IActionResult> QrPunchInternalAsync(QrPunchDto dto)
	{
		if (string.IsNullOrWhiteSpace(dto.QrToken))
		{
			return BadRequest(ApiResponse.Fail("Thiếu mã QR token."));
		}

		string[] parts = dto.QrToken.Trim().Split('|');
		if (parts.Length != 4 || parts[0] != "WFQR" || !int.TryParse(parts[1], out int qrStoreId) || !long.TryParse(parts[2], out long qrTimestamp))
		{
			return BadRequest(ApiResponse.Fail("Mã QR không đúng định dạng."));
		}

		long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
		long diff = now - qrTimestamp;
		if (diff > 10)
		{
			return BadRequest(ApiResponse.Fail("Mã QR đã hết hạn (quá 5 giây). Vui lòng quét mã mới nhất trên màn hình POS."));
		}
		if (diff < -15)
		{
			return BadRequest(ApiResponse.Fail("Thời gian thiết bị không đồng bộ."));
		}

		var store = await _db.Stores.FirstOrDefaultAsync(s => s.Id == qrStoreId && s.IsActive);
		if (store == null || string.IsNullOrEmpty(store.QrSecretKey))
		{
			return NotFound(ApiResponse.Fail("Cửa hàng không tồn tại hoặc đã ngừng hoạt động."));
		}

		string rawData = $"WFQR|{qrStoreId}|{qrTimestamp}";
		byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(store.QrSecretKey), Encoding.UTF8.GetBytes(rawData));
		string expectedSig = Convert.ToHexString(hash)[..16].ToLowerInvariant();
		if (!string.Equals(parts[3], expectedSig, StringComparison.OrdinalIgnoreCase))
		{
			return BadRequest(ApiResponse.Fail("Chữ ký mã QR không hợp lệ."));
		}

		if (!EmployeeId.HasValue)
		{
			return StatusCode(403, ApiResponse.Fail("Tài khoản chưa liên kết nhân viên."));
		}

		DateOnly workDate = DateOnly.TryParse(dto.WorkDate, out var wd) ? wd : DateOnly.FromDateTime(DateTime.Now);
		string action = (dto.Action ?? "auto").Trim().ToLowerInvariant();

		// Kiểm tra nếu nhân viên đang trong ca mở (Open) hôm nay
		var openAttendance = await _db.Attendances
			.Include(a => a.Employee)
			.Include(a => a.Store)
			.FirstOrDefaultAsync(a => a.EmployeeId == EmployeeId.Value && a.WorkDate == workDate && a.ReviewStatus == "Open");

		// Tương thích luồng Camera AI cũ: nếu ca vừa bị AutoCheckoutService tự đóng (IsFaceCheckin && PendingReview)
		// mà nhân viên quét QR tại quán để chốt giờ ra thực tế
		if (openAttendance == null && (action == "check-out" || action == "auto"))
		{
			var autoClosed = await _db.Attendances
				.Include(a => a.Employee)
				.Include(a => a.Store)
				.Where(a => a.EmployeeId == EmployeeId.Value
					&& a.WorkDate == workDate
					&& a.StoreId == store.Id
					&& a.IsFaceCheckin
					&& a.ReviewStatus == "PendingReview"
					&& (!dto.ShiftRegistrationId.HasValue || a.ShiftRegistrationId == dto.ShiftRegistrationId.Value))
				.OrderByDescending(a => a.Id)
				.FirstOrDefaultAsync();
			if (autoClosed != null)
			{
				openAttendance = autoClosed;
			}
		}

		if (action == "check-out" && openAttendance == null)
		{
			return BadRequest(ApiResponse.Fail("Bạn chưa có ca đang mở để kết thúc."));
		}

		if (action == "check-in" && openAttendance != null)
		{
			return BadRequest(ApiResponse.Fail($"Bạn đang trong ca tại {openAttendance.Store?.Name ?? "cửa hàng"} — vui lòng kết thúc ca trước khi vào ca mới."));
		}

		if (openAttendance != null && (action == "check-out" || action == "auto"))
		{
			if (openAttendance.StoreId != store.Id)
			{
				return BadRequest(ApiResponse.Fail($"Bạn đang mở ca tại {openAttendance.Store?.Name}, không thể kết thúc tại {store.Name}."));
			}

			TimeOnly timeNow = TimeOnly.FromDateTime(DateTime.Now);
			if (openAttendance.ActualCheckIn.HasValue && timeNow < openAttendance.ActualCheckIn.Value)
			{
				return BadRequest(ApiResponse.Fail("Giờ ra phải sau giờ vào."));
			}
			openAttendance.ActualCheckOut = timeNow;
			openAttendance.IsFaceCheckin = false;
			openAttendance.ReviewStatus = "PendingReview";
			openAttendance.UpdatedBy = CurrentUserId;
			openAttendance.UpdatedAt = DateTime.UtcNow;
			await _db.SaveChangesAsync();

			if (Role == "Manager")
			{
				var (ok, err) = await ApplyManagerConfirmAsync(openAttendance, new ManagerConfirmAttendanceDto(), trackEdit: false);
				if (!ok)
				{
					return BadRequest(ApiResponse.Fail(err ?? "Không thể tự xác nhận giờ."));
				}
				return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(openAttendance), $"Đã kết thúc ca lúc {timeNow:HH\\:mm} tại {store.Name} và tự xác nhận giờ."));
			}

			return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(openAttendance), $"Đã kết thúc ca lúc {timeNow:HH\\:mm} tại {store.Name}. Giờ sẽ chờ quản lý xác nhận."));
		}

		// Nếu chưa trong ca -> Thực hiện Check-In
		if (dto.ShiftRegistrationId.HasValue)
		{
			var targetReg = await _db.ShiftRegistrations.AsNoTracking()
				.Include(r => r.Store)
				.FirstOrDefaultAsync(r => r.Id == dto.ShiftRegistrationId.Value && r.EmployeeId == EmployeeId.Value);
			if (targetReg != null && targetReg.StoreId != store.Id)
			{
				return BadRequest(ApiResponse.Fail($"Mã QR này của \"{store.Name}\", nhưng ca làm bạn chọn thuộc \"{targetReg.Store?.Name ?? "cửa hàng khác"}\"."));
			}
		}

		var checkInDto = new CheckInDto
		{
			StoreId = store.Id,
			ShiftRegistrationId = dto.ShiftRegistrationId,
			WorkDate = dto.WorkDate
		};
		return await CheckInInternalAsync(checkInDto);
	}

	[HttpPost("face-checkin")]
	[AllowAnonymous]
	[ApiKeyAuthorize]
	public async Task<IActionResult> FaceCheckin([FromBody] FaceCheckinDto dto)
	{
		if (string.IsNullOrWhiteSpace(dto.EmployeeCode))
		{
			return BadRequest(ApiResponse.Fail("Thiếu mã nhân viên."));
		}
		Employee emp = await _db.Employees.FirstOrDefaultAsync((Employee e) => e.EmployeeCode == dto.EmployeeCode && e.IsActive);
		if (emp == null)
		{
			return NotFound(ApiResponse.Fail($"Không tìm thấy nhân viên {dto.EmployeeCode} (hoặc đã nghỉ)."));
		}
		DateOnly workDate = DateOnly.FromDateTime(DateTime.Now);
		TimeOnly now = TimeOnly.FromDateTime(DateTime.Now);
		DateTime nowLocal = DateTime.Now;
		string action = (dto.Action ?? "auto").ToLowerInvariant();

		// Các ca đang MỞ trong ngày (do nhận diện khuôn mặt). Có thể có nhiều nếu NV có
		// nhiều ca rời rạc trong ngày.
		List<Attendance> openRecords = await (from a in _db.Attendances.Include((Attendance a) => a.Employee).Include((Attendance a) => a.Store)
			where a.EmployeeId == emp.Id && a.WorkDate == workDate && a.ReviewStatus == "Open"
			orderby a.Id descending
			select a).ToListAsync();

		// Các ca ĐÃ DUYỆT hôm nay tại CỬA HÀNG NÀY → gộp khối liền kề để biết khung giờ từng ca.
		List<ShiftRegistration> regs = await (from r in _db.ShiftRegistrations.Include((ShiftRegistration r) => r.Store)
			where r.EmployeeId == emp.Id && r.WorkDate == workDate && r.Status == "Approved" && r.StoreId == dto.StoreId
			orderby r.StartTime
			select r).ToListAsync();
		List<ShiftBlockMerge.Block> blocks = ShiftBlockMerge.MergeAdjacent(regs);
		ShiftBlockMerge.Block block = PickBlockForNow(blocks, now);

		// Đang trong ca? → CHỈ dời mốc "thấy cuối" của ĐÚNG ca ứng với thời điểm hiện tại.
		// Nhờ vậy nhiều ca RỜI RẠC (và ca ở cửa hàng khác) không bị gộp nhầm vào nhau.
		// Check-out KHÔNG do nhân viên bấm; job nền sẽ tự chốt ca = mốc thấy cuối khi không
		// còn thấy mặt quá khoảng grace (xem AutoCheckoutService).
		Attendance openForCurrent = null;
		foreach (Attendance o in openRecords)
		{
			ShiftBlockMerge.Block ob = o.ShiftRegistrationId.HasValue
				? ShiftBlockMerge.FindBlockContaining(blocks, o.ShiftRegistrationId.Value)
				: null;
			bool sameBlock = block != null && ob != null && ob.FirstRegistrationId == block.FirstRegistrationId;
			bool nowInsideItsBlock = ob != null && now >= ob.StartTime && now <= ob.EndTime;
			bool noBlockInfo = ob == null && block == null;
			if (sameBlock || nowInsideItsBlock || noBlockInfo)
			{
				openForCurrent = o;
				break;
			}
		}
		if (openForCurrent != null)
		{
			openForCurrent.LastSeenAt = nowLocal;
			// Không ghi đè IsFaceCheckin = true nếu ca này do nhân viên chủ động quét QR / bấm vào ca,
			// tránh việc AutoCheckoutService tự đóng ca giữa chừng khi nhân viên rời vùng camera.
			openForCurrent.UpdatedBy = emp.UserId;
			openForCurrent.UpdatedAt = DateTime.UtcNow;
			if (action == "out")
			{
				// Ép chốt ca ngay (ít khi dùng) — lấy mốc hiện tại làm giờ ra.
				openForCurrent.ActualCheckOut = now;
				openForCurrent.ReviewStatus = "PendingReview";
			}
			await _db.SaveChangesAsync();
			return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(openForCurrent),
				action == "out" ? "Đã chốt ca." : "Đang trong ca — cập nhật mốc thấy gần nhất."));
		}

		if (action == "out")
		{
			return BadRequest(ApiResponse.Fail("Không có ca đang mở để chấm ra."));
		}

		// Chấm vào (check-in): cần ca đã duyệt hôm nay tại cửa hàng này.
		if (regs.Count == 0)
		{
			return BadRequest(ApiResponse.Fail("Không có ca đã duyệt hôm nay tại cửa hàng này."));
		}
		if (block == null)
		{
			return BadRequest(ApiResponse.Fail("Không tìm thấy khối ca phù hợp."));
		}
		List<int> blockRegIds = block.RegistrationIds;
		Attendance existingForBlock = await (from a in _db.Attendances.Include((Attendance a) => a.Employee).Include((Attendance a) => a.Store)
			where a.EmployeeId == emp.Id && a.WorkDate == workDate && a.ShiftRegistrationId.HasValue && blockRegIds.Contains(a.ShiftRegistrationId.Value)
			orderby a.Id descending
			select a).FirstOrDefaultAsync();
		if (existingForBlock != null)
		{
			// Ca trước đó bị JOB tự chốt (chưa ai duyệt) và nhân viên QUAY LẠI khi vẫn còn
			// trong khung giờ ca → MỞ LẠI đúng ca đó, tính giờ liên tục (giờ ra sẽ là mốc
			// thấy mặt cuối cùng thật khi họ rời hẳn).
			bool autoClosed = existingForBlock.IsFaceCheckin && existingForBlock.ReviewStatus == "PendingReview";
			bool withinShift = now <= block.EndTime;
			if (autoClosed && withinShift)
			{
				existingForBlock.ReviewStatus = "Open";
				existingForBlock.ActualCheckOut = null;
				existingForBlock.LastSeenAt = nowLocal;
				existingForBlock.IsFaceCheckin = true;
				existingForBlock.UpdatedBy = emp.UserId;
				existingForBlock.UpdatedAt = DateTime.UtcNow;
				await _db.SaveChangesAsync();
				return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(existingForBlock), "Nhân viên quay lại trong ca — tiếp tục tính giờ."));
			}
			return Ok(ApiResponse.Ok("Đã chấm công cho khối ca này hôm nay."));
		}

		// Chặn "chấm sớm": chỉ tạo ca mới khi đã gần tới giờ ca (trong khoảng N phút trước
		// giờ bắt đầu) và chưa quá giờ kết thúc. Tránh người chỉ ghé qua như KHÁCH trước giờ
		// làm bị tạo bản ghi (và bị tính công sai khi duyệt).
		int earlyMinutes = _config.GetValue<int?>("FaceAi:CheckinEarlyMinutes") ?? 15;
		TimeOnly earliestAllowed = block.StartTime.AddMinutes(-earlyMinutes);
		bool wrapped = earliestAllowed > block.StartTime; // AddMinutes lùi qua nửa đêm (ca rất sớm, hiếm)
		bool inWindow = wrapped
			? (now >= earliestAllowed || now <= block.EndTime)
			: (now >= earliestAllowed && now <= block.EndTime);
		if (!inWindow)
		{
			return Ok(ApiResponse.Ok($"Chưa tới giờ ca (bắt đầu {block.StartTime:HH:mm}). Chưa ghi nhận chấm công."));
		}
		Attendance attendance = new Attendance
		{
			EmployeeId = emp.Id,
			StoreId = block.StoreId,
			WorkDate = workDate,
			ShiftRegistrationId = block.FirstRegistrationId,
			ActualCheckIn = now,
			CheckIn = block.StartTime,
			CheckOut = null,
			Status = "Worked",
			ReviewStatus = "Open",
			IsFaceCheckin = true,
			LastSeenAt = nowLocal,
			CreatedBy = emp.UserId
		};
		try
		{
			_db.Attendances.Add(attendance);
			await _db.SaveChangesAsync();
		}
		catch (DbUpdateException ex)
		{
			return BadRequest(ApiResponse.Fail(MapAttendanceDbError(ex)));
		}
		await _db.Entry(attendance).Reference((Attendance a) => a.Employee).LoadAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Store).LoadAsync();
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(attendance), "Đã chấm vào ca (nhận diện khuôn mặt)."));
	}

	private static ShiftBlockMerge.Block PickBlockForNow(List<ShiftBlockMerge.Block> blocks, TimeOnly now)
	{
		if (blocks == null || blocks.Count == 0)
		{
			return null;
		}
		ShiftBlockMerge.Block containing = blocks.FirstOrDefault((ShiftBlockMerge.Block b) => now >= b.StartTime && now <= b.EndTime);
		if (containing != null)
		{
			return containing;
		}
		ShiftBlockMerge.Block upcoming = (from b in blocks
			where b.StartTime >= now
			orderby b.StartTime
			select b).FirstOrDefault();
		return upcoming ?? blocks[0];
	}

	private static string MapAttendanceDbError(DbUpdateException ex)
	{
		string text = ex.InnerException?.Message ?? ex.Message;
		if (text.Contains("UQ_Attendances_Employee_ShiftReg", StringComparison.OrdinalIgnoreCase) || text.Contains("UQ_Attendances", StringComparison.OrdinalIgnoreCase) || (text.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) && text.Contains("Attendances", StringComparison.OrdinalIgnoreCase)))
		{
			return "Đã chấm công cho khối ca này. Chọn ca khác hoặc liên hệ QL nếu cần sửa.";
		}
		if (text.Length <= 280)
		{
			return text;
		}
		return text.Substring(0, 280);
	}

	[HttpPost("{id:int}/check-out")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> CheckOut(int id)
	{
		Attendance a = await _db.Attendances.Include((Attendance x) => x.Employee).Include((Attendance x) => x.Store).FirstOrDefaultAsync((Attendance x) => x.Id == id);
		if (a == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bản ghi."));
		}
		if (a.ReviewStatus != "Open")
		{
			return BadRequest(ApiResponse.Fail("Ca này không ở trạng thái đang làm."));
		}
		bool isSelf = EmployeeId.HasValue && EmployeeId.Value == a.EmployeeId;
		if (Role == "Employee" || (Role == "Manager" && isSelf))
		{
			return BadRequest(ApiResponse.Fail("Tính năng tự bấm kết thúc ca cũ đã ngừng hỗ trợ. Vui lòng tải lại trang (F5) và quét mã QR tại máy POS quán để kết thúc ca."));
		}
		else
		{
			UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
			if (!(await userStoreScope.CanAccessStoreAsync(a.StoreId)))
			{
				return StatusCode(403, ApiResponse.Fail("Không có quyền chấm công tại cửa hàng này."));
			}
		}
		TimeOnly timeOnly = TimeOnly.FromDateTime(DateTime.Now);
		if (a.ActualCheckIn.HasValue && timeOnly <= a.ActualCheckIn.Value)
		{
			return BadRequest(ApiResponse.Fail("Giờ ra phải sau giờ vào."));
		}
		a.ActualCheckOut = timeOnly;
		a.ReviewStatus = "PendingReview";
		a.UpdatedBy = CurrentUserId;
		a.UpdatedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		if (Role == "Manager" && isSelf)
		{
			var (flag, text) = await ApplyManagerConfirmAsync(a, new ManagerConfirmAttendanceDto(), trackEdit: false);
			if (!flag)
			{
				return BadRequest(ApiResponse.Fail(text ?? "Không thể tự xác nhận giờ."));
			}
			return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(a), "Đã kết thúc ca và tự xác nhận giờ."));
		}
		return Ok(ApiResponse<AttendanceDto>.Ok(message: (Role == "Employee") ? "Đã kết thúc ca — chờ quản lý xác nhận giờ." : "Đã chấm ra ca.", data: await MapDtoAsync(a)));
	}

	[HttpPost("{id:int}/manager-set-times")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> ManagerSetTimes(int id, [FromBody] ManagerConfirmAttendanceDto dto)
	{
		Attendance a = await _db.Attendances.Include((Attendance x) => x.Employee).Include((Attendance x) => x.Store).FirstOrDefaultAsync((Attendance x) => x.Id == id);
		if (a == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bản ghi."));
		}
		if (a.ReviewStatus != "Open" && a.ReviewStatus != "PendingReview")
		{
			return BadRequest(ApiResponse.Fail("Chỉ sửa bản ghi đang ca hoặc chờ QL xác nhận."));
		}
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(a.StoreId)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền."));
		}
		if (dto.Absent)
		{
			a.Status = "Absent";
			a.CheckIn = new TimeOnly(0, 0);
			a.CheckOut = new TimeOnly(0, 1);
			a.OvertimeHours = 0m;
			a.ReviewStatus = "Confirmed";
			a.Note = dto.Note;
			a.UpdatedBy = CurrentUserId;
			a.UpdatedAt = DateTime.UtcNow;
			await _db.SaveChangesAsync();
			return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(a), "Đã xác nhận không đi làm."));
		}
		if (!string.IsNullOrWhiteSpace(dto.CheckIn) && TimeOnly.TryParse(dto.CheckIn, out var result))
		{
			a.ActualCheckIn = result;
		}
		if (!string.IsNullOrWhiteSpace(dto.CheckOut) && TimeOnly.TryParse(dto.CheckOut, out var result2))
		{
			a.ActualCheckOut = result2;
		}
		if (!a.ActualCheckIn.HasValue || !a.ActualCheckOut.HasValue)
		{
			return BadRequest(ApiResponse.Fail("Cần nhập đủ giờ vào và giờ ra."));
		}
		if (a.ActualCheckOut <= a.ActualCheckIn)
		{
			return BadRequest(ApiResponse.Fail("Giờ ra phải sau giờ vào."));
		}
		if (a.ReviewStatus == "Open")
		{
			a.ReviewStatus = "PendingReview";
		}
		var (flag, text) = await ApplyManagerConfirmAsync(a, dto, trackEdit: true);
		if (!flag)
		{
			return BadRequest(ApiResponse.Fail(text ?? "Không thể lưu giờ."));
		}
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(a), "Đã lưu giờ chấm công."));
	}

	[HttpPost("{id:int}/manager-confirm")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> ManagerConfirm(int id, [FromBody] ManagerConfirmAttendanceDto dto)
	{
		Attendance a = await _db.Attendances.Include((Attendance x) => x.Employee).Include((Attendance x) => x.Store).FirstOrDefaultAsync((Attendance x) => x.Id == id);
		if (a == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bản ghi."));
		}
		if (a.ReviewStatus != "PendingReview")
		{
			return BadRequest(ApiResponse.Fail("Chỉ duyệt bản ghi đã kết thúc ca (chờ QL)."));
		}
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		bool isSelf = EmployeeId.HasValue && a.EmployeeId == EmployeeId.Value;
		bool flag = !isSelf;
		bool flag2 = flag;
		if (flag2)
		{
			flag2 = !(await userStoreScope.CanAccessStoreAsync(a.StoreId));
		}
		if (flag2)
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền duyệt cửa hàng này."));
		}
		if (dto.Absent)
		{
			a.Status = "Absent";
			a.CheckIn = new TimeOnly(0, 0);
			a.CheckOut = new TimeOnly(0, 1);
			a.OvertimeHours = 0m;
			a.ReviewStatus = "Confirmed";
			a.Note = dto.Note;
			a.UpdatedBy = CurrentUserId;
			a.UpdatedAt = DateTime.UtcNow;
			await _db.SaveChangesAsync();
			return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(a), "Đã xác nhận không đi làm."));
		}
		var (flag3, text) = await ApplyManagerConfirmAsync(a, dto, !isSelf, allowTimeOverride: Role == "Admin");
		if (!flag3)
		{
			return BadRequest(ApiResponse.Fail(text ?? "Không thể duyệt."));
		}
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(a), isSelf ? "Đã xác nhận giờ chấm công (bản thân)." : "Đã lưu giờ chấm công."));
	}

	private async Task<(bool Ok, string? Error)> ApplyManagerConfirmAsync(Attendance a, ManagerConfirmAttendanceDto dto, bool trackEdit, bool allowTimeOverride = true)
	{
		if (a.ReviewStatus != "PendingReview")
		{
			return (Ok: false, Error: "Chỉ duyệt bản ghi đã kết thúc ca (chờ QL).");
		}
		if (!a.ActualCheckIn.HasValue || !a.ActualCheckOut.HasValue)
		{
			return (Ok: false, Error: "Thiếu giờ chấm thực tế.");
		}
		(TimeOnly, TimeOnly) tuple = await GetShiftTimesAsync(a);
		TimeOnly item = tuple.Item1;
		TimeOnly item2 = tuple.Item2;
		(TimeOnly CheckIn, TimeOnly CheckOut) tuple2 = AttendanceRules.ResolveFinalTimes(item, item2, a.ActualCheckIn.Value, a.ActualCheckOut.Value);
		TimeOnly item3 = tuple2.CheckIn;
		TimeOnly item4 = tuple2.CheckOut;
		bool flag = false;
		TimeOnly result;
		TimeOnly result2;
		if (!string.IsNullOrWhiteSpace(dto.CheckIn) || !string.IsNullOrWhiteSpace(dto.CheckOut))
		{
			if (!string.IsNullOrWhiteSpace(dto.CheckIn))
			{
				if (!TimeOnly.TryParse(dto.CheckIn, out result))
				{
					return (Ok: false, Error: "Giờ vào không hợp lệ (HH:mm).");
				}
				result = AttendanceRules.TruncateToMinute(result);
			}
			else
			{
				result = item3;
			}
			if (!string.IsNullOrWhiteSpace(dto.CheckOut))
			{
				if (!TimeOnly.TryParse(dto.CheckOut, out result2))
				{
					return (Ok: false, Error: "Giờ ra không hợp lệ (HH:mm).");
				}
				result2 = AttendanceRules.TruncateToMinute(result2);
			}
			else
			{
				result2 = item4;
			}
			if (result2 <= result)
			{
				return (Ok: false, Error: "Giờ ra phải sau giờ vào.");
			}
			flag = result != item3 || result2 != item4;
			if (!allowTimeOverride && flag)
			{
				throw new AttendanceAdjustmentException(403, "Quản lý không được sửa giờ chấm công. Vui lòng gửi giải trình để Admin duyệt.");
			}
		}
		else
		{
			result = item3;
			result2 = item4;
		}
		decimal standardHours = AttendanceRules.CalcWorkedHours(item, item2);
		AttendanceRules.ApplyWorkedTimes(a, result, result2, standardHours);
		a.ReviewStatus = "Confirmed";
		if (!string.IsNullOrWhiteSpace(dto.Note))
		{
			a.Note = dto.Note;
		}
		if (trackEdit && flag)
		{
			a.EditCount++;
			// Sửa lệch gợi ý (VD: kéo giờ ra vượt ca) → cờ bất thường ngay để Admin theo dõi
			a.FlaggedForReview = true;
			string overrideNote = $"⚠ QL sửa giờ (gợi ý {item3:HH\\:mm}-{item4:HH\\:mm} → {result:HH\\:mm}-{result2:HH\\:mm})";
			a.Note = string.IsNullOrWhiteSpace(a.Note) ? overrideNote : $"{a.Note} | {overrideNote}";
		}
		a.UpdatedBy = CurrentUserId;
		a.UpdatedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return (Ok: true, Error: null);
	}

	[HttpPost]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> Create([FromBody] CreateAttendanceDto dto)
	{
		UserStoreScope scope = new UserStoreScope(_db, base.User);
		bool flag = !(await scope.CanAccessStoreAsync(dto.StoreId));
		bool flag2 = flag;
		if (!flag2)
		{
			flag2 = !(await scope.CanAccessEmployeeAsync(dto.EmployeeId));
		}
		if (flag2)
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền thao tác cửa hàng/nhân viên này."));
		}
		if (!DateOnly.TryParse(dto.WorkDate, out var workDate))
		{
			return BadRequest(ApiResponse.Fail("WorkDate không hợp lệ."));
		}
		if (workDate > DateOnly.FromDateTime(DateTime.Today))
		{
			return BadRequest(ApiResponse.Fail("Không thể chấm công cho ngày tương lai."));
		}
		if (!TimeOnly.TryParse(dto.CheckIn, out var checkIn) || !TimeOnly.TryParse(dto.CheckOut, out var checkOut))
		{
			return BadRequest(ApiResponse.Fail("Giờ vào/ra không hợp lệ (HH:mm)."));
		}
		if (checkOut <= checkIn)
		{
			return BadRequest(ApiResponse.Fail("Giờ ra phải sau giờ vào."));
		}
		if (await _db.Attendances.AnyAsync((Attendance a) => a.EmployeeId == dto.EmployeeId && a.StoreId == dto.StoreId && a.WorkDate == workDate))
		{
			return BadRequest(ApiResponse.Fail("Đã có bản ghi chấm công cho nhân viên này ngày này."));
		}
		decimal standardHours = await AttendanceRules.GetStandardHoursAsync(_db, dto.EmployeeId, dto.StoreId, workDate);
		Attendance attendance = new Attendance
		{
			EmployeeId = dto.EmployeeId,
			StoreId = dto.StoreId,
			WorkDate = workDate,
			Note = dto.Note,
			CreatedBy = CurrentUserId
		};
		AttendanceRules.ApplyWorkedTimes(attendance, checkIn, checkOut, standardHours);
		attendance.ReviewStatus = "Confirmed";
		_db.Attendances.Add(attendance);
		await _db.SaveChangesAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Employee).LoadAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Store).LoadAsync();
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(attendance), "Chấm công thành công."));
	}

	[HttpPost("mark-absent")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> MarkAbsent([FromBody] MarkAbsentDto dto)
	{
		UserStoreScope scope = new UserStoreScope(_db, base.User);
		bool flag = !(await scope.CanAccessStoreAsync(dto.StoreId));
		bool flag2 = flag;
		if (!flag2)
		{
			flag2 = !(await scope.CanAccessEmployeeAsync(dto.EmployeeId));
		}
		if (flag2)
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền thao tác cửa hàng/nhân viên này."));
		}
		if (!DateOnly.TryParse(dto.WorkDate, out var workDate))
		{
			return BadRequest(ApiResponse.Fail("WorkDate không hợp lệ."));
		}
		if (await _db.Attendances.AnyAsync((Attendance a) => a.EmployeeId == dto.EmployeeId && a.StoreId == dto.StoreId && a.WorkDate == workDate))
		{
			return BadRequest(ApiResponse.Fail("Đã có bản ghi cho ngày này."));
		}
		Attendance attendance = new Attendance
		{
			EmployeeId = dto.EmployeeId,
			StoreId = dto.StoreId,
			WorkDate = workDate,
			CheckIn = new TimeOnly(0, 0),
			CheckOut = new TimeOnly(0, 1),
			Status = "Absent",
			OvertimeHours = 0m,
			Note = dto.Note,
			CreatedBy = CurrentUserId
		};
		_db.Attendances.Add(attendance);
		await _db.SaveChangesAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Employee).LoadAsync();
		await _db.Entry(attendance).Reference((Attendance a) => a.Store).LoadAsync();
		return Ok(ApiResponse<AttendanceDto>.Ok(await MapDtoAsync(attendance), "Đã ghi nhận không đi làm."));
	}

	[HttpPut("{id:int}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> Update(int id, [FromBody] UpdateAttendanceDto dto)
	{
		Attendance a = await _db.Attendances.FindAsync(id);
		if (a == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bản ghi."));
		}
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(a.StoreId)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền sửa bản ghi này."));
		}
		if (a.Status == "Absent")
		{
			return BadRequest(ApiResponse.Fail("Bản ghi vắng không chỉnh giờ. Xóa và tạo mới nếu cần."));
		}
		if (!TimeOnly.TryParse(dto.CheckIn, out var checkIn) || !TimeOnly.TryParse(dto.CheckOut, out var checkOut))
		{
			return BadRequest(ApiResponse.Fail("Giờ không hợp lệ."));
		}
		if (checkOut <= checkIn)
		{
			return BadRequest(ApiResponse.Fail("Giờ ra phải sau giờ vào."));
		}
		if (await _db.Attendances.AsNoTracking().AnyAsync(other =>
			other.Id != a.Id
			&& other.EmployeeId == a.EmployeeId
			&& other.StoreId == a.StoreId
			&& other.WorkDate == a.WorkDate
			&& other.Status == "Worked"
			&& other.CheckOut != null
			&& other.CheckIn < checkOut
			&& other.CheckOut.Value > checkIn))
		{
			return Conflict(ApiResponse.Fail("Khung giờ cập nhật bị trùng với ca đã chấm khác trong ngày."));
		}
		(TimeOnly, TimeOnly) tuple = await GetShiftTimesAsync(a);
		TimeOnly item = tuple.Item1;
		TimeOnly item2 = tuple.Item2;
		decimal standardHours = AttendanceRules.CalcWorkedHours(item, item2);
		AttendanceRules.ApplyWorkedTimes(a, checkIn, checkOut, standardHours);
		a.ReviewStatus = "Confirmed";
		a.EditCount++;
		a.FlaggedForReview = true;
		a.Note = dto.Note;
		a.UpdatedBy = CurrentUserId;
		a.UpdatedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Cập nhật thành công."));
	}

	[HttpDelete("{id:int}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> Delete(int id)
	{
		Attendance a = await _db.Attendances.FindAsync(id);
		if (a == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy bản ghi."));
		}
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(a.StoreId)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền xóa bản ghi này."));
		}
		_db.Attendances.Remove(a);
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Đã xóa bản ghi chấm công."));
	}

	private async Task<(TimeOnly Start, TimeOnly End)> GetShiftTimesAsync(Attendance a)
	{
		List<ShiftRegistration> list = await (from r in _db.ShiftRegistrations.AsNoTracking().Include((ShiftRegistration r) => r.Store)
			where r.EmployeeId == a.EmployeeId && r.StoreId == a.StoreId && r.WorkDate == a.WorkDate && r.Status == "Approved"
			orderby r.StartTime
			select r).ToListAsync();
		if (list.Count > 0)
		{
			List<ShiftBlockMerge.Block> blocks = ShiftBlockMerge.MergeAdjacent(list);
			ShiftBlockMerge.Block block = ShiftBlockMerge.FindBlockForAttendance(blocks, a);
			if (block != null)
			{
				return (Start: block.StartTime, End: block.EndTime);
			}
		}
		decimal num = (await _db.Stores.AsNoTracking().FirstOrDefaultAsync((Store s) => s.Id == a.StoreId))?.StandardWorkHoursPerDay ?? 8m;
		return (Start: new TimeOnly(8, 0), End: new TimeOnly(8, 0).AddHours((double)num));
	}

	private async Task<AttendanceDto> MapDtoAsync(Attendance a)
	{
		decimal standard = default(decimal);
		if (a.Status == "Worked")
		{
			(TimeOnly, TimeOnly) tuple = await GetShiftTimesAsync(a);
			TimeOnly item = tuple.Item1;
			TimeOnly item2 = tuple.Item2;
			standard = AttendanceRules.CalcWorkedHours(item, item2);
		}
		string scheduledStart = null;
		string scheduledEnd = null;
		string suggestedIn = null;
		string suggestedOut = null;
		if (a.Status == "Worked" && a.ActualCheckIn.HasValue && (a.ReviewStatus == "Open" || a.ReviewStatus == "PendingReview"))
		{
			(TimeOnly, TimeOnly) tuple2 = await GetShiftTimesAsync(a);
			TimeOnly item3 = tuple2.Item1;
			TimeOnly item4 = tuple2.Item2;
			scheduledStart = item3.ToString("HH:mm");
			scheduledEnd = item4.ToString("HH:mm");
			if (a.ActualCheckOut.HasValue)
			{
				(TimeOnly CheckIn, TimeOnly CheckOut) tuple3 = AttendanceRules.ResolveFinalTimes(item3, item4, a.ActualCheckIn.Value, a.ActualCheckOut.Value);
				TimeOnly item5 = tuple3.CheckIn;
				TimeOnly item6 = tuple3.CheckOut;
				suggestedIn = item5.ToString("HH:mm");
				suggestedOut = item6.ToString("HH:mm");
			}
		}
		return new AttendanceDto
		{
			Id = a.Id,
			EmployeeId = a.EmployeeId,
			EmployeeName = (a.Employee?.FullName ?? ""),
			EmployeeCode = (a.Employee?.EmployeeCode ?? ""),
			StoreId = a.StoreId,
			StoreName = (a.Store?.Name ?? ""),
			WorkDate = a.WorkDate.ToString("yyyy-MM-dd"),
			CheckIn = ((a.ReviewStatus == "Confirmed" || a.CheckOut.HasValue) ? a.CheckIn.ToString("HH:mm") : (suggestedIn ?? a.CheckIn.ToString("HH:mm"))),
			CheckOut = a.CheckOut?.ToString("HH:mm"),
			IsOpen = a.IsOpen,
			WorkedHours = a.WorkedHours,
			OvertimeHours = a.OvertimeHours,
			StandardHours = standard,
			Status = a.Status,
			StatusLabel = AttendanceStatuses.Label(a.Status),
			ReviewStatus = a.ReviewStatus,
			ReviewStatusLabel = AttendanceReviewStatuses.Label(a.ReviewStatus),
			ShiftRegistrationId = a.ShiftRegistrationId,
			ScheduledStart = scheduledStart,
			ScheduledEnd = scheduledEnd,
			ActualCheckIn = a.ActualCheckIn?.ToString("HH:mm"),
			ActualCheckOut = a.ActualCheckOut?.ToString("HH:mm"),
			SuggestedCheckIn = suggestedIn,
			SuggestedCheckOut = suggestedOut,
			EditCount = a.EditCount,
			FlaggedForReview = a.FlaggedForReview,
			Note = a.Note,
			CreatedAt = a.CreatedAt.ToString("yyyy-MM-dd HH:mm")
		};
	}
}
