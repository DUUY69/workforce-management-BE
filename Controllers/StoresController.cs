using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;
using WorkforceManagement.Api.Models;
using WorkforceManagement.Api.Models.Store;
using WorkforceManagement.Api.Services;

namespace WorkforceManagement.Api.Controllers;

[ApiController]
[Route("api/stores")]
[Authorize]
public class StoresController : ControllerBase
{
	private readonly AppDbContext _db;

	private string Role => base.User.FindFirstValue("http://schemas.microsoft.com/ws/2008/06/identity/claims/role") ?? "";

	private bool IsAdmin => Role == "Admin";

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

	public StoresController(AppDbContext db)
	{
		_db = db;
	}

	[HttpGet("options")]
	public async Task<IActionResult> GetOptions()
	{
		return Ok(ApiResponse<List<StoreDto>>.Ok(await (from s in _db.Stores
			where s.IsActive
			orderby s.Name
			select new StoreDto
			{
				Id = s.Id,
				Name = s.Name,
				Address = s.Address,
				Phone = s.Phone,
				Brand = s.Brand,
				Area = s.Area,
				IsActive = s.IsActive,
				EmployeeCount = s.EmployeeStores.Count,
				StandardWorkHoursPerDay = s.StandardWorkHoursPerDay,
				OvertimeRateMultiplier = s.OvertimeRateMultiplier,
				RequiredStaffPerDay = s.RequiredStaffPerDay
			}).ToListAsync()));
	}

	[HttpGet("assigned")]
	public async Task<IActionResult> GetAssigned()
	{
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		List<int> storeIds = await userStoreScope.GetManagedStoreIdsAsync();
		IQueryable<Store> source = _db.Stores.Where((Store s) => s.IsActive);
		if (storeIds != null)
		{
			if (storeIds.Count == 0)
			{
				return Ok(ApiResponse<List<StoreDto>>.Ok(new List<StoreDto>()));
			}
			source = source.Where((Store s) => storeIds.Contains(s.Id));
		}
		return Ok(ApiResponse<List<StoreDto>>.Ok(await (from s in source
			orderby s.Name
			select new StoreDto
			{
				Id = s.Id,
				Name = s.Name,
				Address = s.Address,
				Phone = s.Phone,
				Brand = s.Brand,
				Area = s.Area,
				IsActive = s.IsActive,
				EmployeeCount = s.EmployeeStores.Count,
				StandardWorkHoursPerDay = s.StandardWorkHoursPerDay,
				OvertimeRateMultiplier = s.OvertimeRateMultiplier,
				RequiredStaffPerDay = s.RequiredStaffPerDay,
				QrSecretKey = s.QrSecretKey
			}).ToListAsync()));
	}

	private static StoreDto MapStore(Store s, int employeeCount)
	{
		List<StoreManagerSummaryDto> managers = s.StoreManagers
			.Where(sm => sm.Employee != null)
			.GroupBy(sm => sm.EmployeeId)
			.Select(g => g.First().Employee!)
			.OrderBy(e => e.FullName)
			.Select(e => new StoreManagerSummaryDto
			{
				EmployeeId = e.Id,
				FullName = e.FullName,
				EmployeeCode = e.EmployeeCode
			})
			.ToList();

		if (managers.Count == 0 && s.Manager != null)
		{
			managers.Add(new StoreManagerSummaryDto
			{
				EmployeeId = s.Manager.Id,
				FullName = s.Manager.FullName,
				EmployeeCode = s.Manager.EmployeeCode
			});
		}

		return new StoreDto
		{
			Id = s.Id,
			Name = s.Name,
			Address = s.Address,
			Phone = s.Phone,
			Brand = s.Brand,
			Area = s.Area,
			IsActive = s.IsActive,
			EmployeeCount = employeeCount,
			StandardWorkHoursPerDay = s.StandardWorkHoursPerDay,
			OvertimeRateMultiplier = s.OvertimeRateMultiplier,
			RequiredStaffPerDay = ((s.RequiredStaffPerDay > 0) ? s.RequiredStaffPerDay : 5),
			ManagerEmployeeId = managers.FirstOrDefault()?.EmployeeId ?? s.ManagerEmployeeId,
			ManagerName = managers.Count > 0 ? string.Join(", ", managers.Select(m => m.FullName)) : s.Manager?.FullName,
			ManagerCode = managers.Count == 1 ? managers[0].EmployeeCode : (managers.Count == 0 ? s.Manager?.EmployeeCode : null),
			ManagerEmployeeIds = managers.Select(m => m.EmployeeId).ToList(),
			Managers = managers,
			CheckinCameraRtsp = s.CheckinCameraRtsp,
			CheckinCameraEnabled = s.CheckinCameraEnabled,
			CheckinRoi = s.CheckinRoi,
			QrSecretKey = s.QrSecretKey
		};
	}

	[HttpGet]
	public async Task<IActionResult> GetAll()
	{
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		List<int> storeIds = await userStoreScope.GetManagedStoreIdsAsync();
		if (storeIds != null && storeIds.Count == 0)
		{
			return Ok(ApiResponse<List<StoreDto>>.Ok(new List<StoreDto>()));
		}
		IQueryable<Store> source = _db.Stores
			.Include((Store store) => store.Manager)
			.Include((Store store) => store.StoreManagers)
				.ThenInclude((StoreManager sm) => sm.Employee)
			.AsQueryable();
		if (storeIds != null)
		{
			source = source.Where((Store store) => storeIds.Contains(store.Id));
		}
		// Mặc định chỉ CH đang hoạt động; ?includeInactive=true để trang DS cửa hàng xem cả tạm dừng.
		bool includeInactive = string.Equals(Request.Query["includeInactive"].FirstOrDefault(), "true", StringComparison.OrdinalIgnoreCase)
			|| string.Equals(Request.Query["includeInactive"].FirstOrDefault(), "1", StringComparison.OrdinalIgnoreCase);
		if (!(IsAdmin && includeInactive))
		{
			source = source.Where((Store store) => store.IsActive);
		}
		List<Store> list = await source.OrderBy((Store store) => store.Name).ToListAsync();
		List<StoreDto> result = new List<StoreDto>();
		foreach (Store s in list)
		{
			int employeeCount = await _db.EmployeeStores.CountAsync((EmployeeStore es) => es.StoreId == s.Id);
			result.Add(MapStore(s, employeeCount));
		}
		return Ok(ApiResponse<List<StoreDto>>.Ok(result));
	}

	[HttpGet("{id:int}")]
	public async Task<IActionResult> GetById(int id)
	{
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(id)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền xem cửa hàng này."));
		}
		Store s = await _db.Stores
			.Include((Store x) => x.Manager)
			.Include((Store x) => x.StoreManagers)
				.ThenInclude((StoreManager sm) => sm.Employee)
			.FirstOrDefaultAsync((Store x) => x.Id == id);
		if (s == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy cửa hàng."));
		}
		return Ok(ApiResponse<StoreDto>.Ok(MapStore(s, await _db.EmployeeStores.CountAsync((EmployeeStore es) => es.StoreId == id))));
	}

	[HttpPost]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> Create([FromBody] CreateStoreDto dto)
	{
		if (string.IsNullOrWhiteSpace(dto.Name))
		{
			return BadRequest(ApiResponse.Fail("Tên cửa hàng không được để trống."));
		}

		List<int> requestedManagerIds = dto.ManagerEmployeeIds != null
			? dto.ManagerEmployeeIds.Distinct().ToList()
			: (dto.ManagerEmployeeId.HasValue ? new List<int> { dto.ManagerEmployeeId.Value } : new List<int>());
		if (requestedManagerIds.Count > 0)
		{
			var (_, managerError) = await StoreManagerSync.ValidateManagersAsync(_db, requestedManagerIds);
			if (managerError != null)
			{
				return BadRequest(ApiResponse.Fail(managerError));
			}
		}

		Store store = new Store
		{
			Name = dto.Name.Trim(),
			Address = dto.Address,
			Phone = dto.Phone,
			Brand = (string.IsNullOrWhiteSpace(dto.Brand) ? null : dto.Brand.Trim()),
			Area = (string.IsNullOrWhiteSpace(dto.Area) ? null : dto.Area.Trim()),
			StandardWorkHoursPerDay = ((dto.StandardWorkHoursPerDay > (decimal?)0m) ? dto.StandardWorkHoursPerDay.Value : 8m),
			OvertimeRateMultiplier = ((dto.OvertimeRateMultiplier > (decimal?)0m) ? dto.OvertimeRateMultiplier.Value : 1.5m),
			QrSecretKey = StoreQrSchemaEnsure.GenerateStoreKey()
		};

		await using var transaction = await _db.Database.BeginTransactionAsync();
		_db.Stores.Add(store);
		await _db.SaveChangesAsync();

		if (requestedManagerIds.Count > 0)
		{
			string? assignErr = await StoreManagerSync.SetStoreManagersAsync(_db, store, requestedManagerIds);
			if (assignErr != null)
			{
				return BadRequest(ApiResponse.Fail(assignErr));
			}
			store.UpdatedAt = DateTime.UtcNow;
			await _db.SaveChangesAsync();
		}

		await transaction.CommitAsync();
		await _db.Entry(store).Reference((Store s) => s.Manager).LoadAsync();
		await _db.Entry(store).Collection((Store s) => s.StoreManagers).Query().Include(sm => sm.Employee).LoadAsync();
		return Ok(ApiResponse<StoreDto>.Ok(MapStore(store, 0), "Tạo cửa hàng thành công."));
	}

	[HttpPut("{id:int}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> Update(int id, [FromBody] UpdateStoreDto dto)
	{
		Store store = await _db.Stores
			.Include(s => s.StoreManagers)
			.FirstOrDefaultAsync(s => s.Id == id);
		if (store == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy cửa hàng."));
		}
		store.Name = dto.Name.Trim();
		store.Address = dto.Address;
		store.Phone = dto.Phone;
		store.Brand = (string.IsNullOrWhiteSpace(dto.Brand) ? null : dto.Brand.Trim());
		store.Area = (string.IsNullOrWhiteSpace(dto.Area) ? null : dto.Area.Trim());
		if (dto.StandardWorkHoursPerDay > (decimal?)0m)
		{
			store.StandardWorkHoursPerDay = dto.StandardWorkHoursPerDay.Value;
		}
		if (dto.OvertimeRateMultiplier > (decimal?)0m)
		{
			store.OvertimeRateMultiplier = dto.OvertimeRateMultiplier.Value;
		}
		if (dto.CheckinCameraRtsp != null)
		{
			store.CheckinCameraRtsp = string.IsNullOrWhiteSpace(dto.CheckinCameraRtsp) ? null : dto.CheckinCameraRtsp.Trim();
		}
		if (dto.CheckinCameraEnabled.HasValue)
		{
			store.CheckinCameraEnabled = dto.CheckinCameraEnabled.Value;
		}
		if (dto.CheckinRoi != null)
		{
			store.CheckinRoi = string.IsNullOrWhiteSpace(dto.CheckinRoi) ? null : dto.CheckinRoi.Trim();
		}

		if (dto.ManagerEmployeeIds != null)
		{
			string? err = await StoreManagerSync.SetStoreManagersAsync(_db, store, dto.ManagerEmployeeIds);
			if (err != null)
			{
				return BadRequest(ApiResponse.Fail(err));
			}
		}
		else if (dto.ManagerEmployeeId != store.ManagerEmployeeId)
		{
			IEnumerable<int> fallbackIds = dto.ManagerEmployeeId.HasValue
				? new[] { dto.ManagerEmployeeId.Value }
				: Array.Empty<int>();
			string? err = await StoreManagerSync.SetStoreManagersAsync(_db, store, fallbackIds);
			if (err != null)
			{
				return BadRequest(ApiResponse.Fail(err));
			}
		}

		store.UpdatedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Cập nhật thành công."));
	}

	[HttpPut("bulk-manager")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> BulkAssignManager([FromBody] BulkAssignStoreManagerDto dto)
	{
		if (dto == null || dto.StoreIds == null || dto.StoreIds.Count == 0)
		{
			return BadRequest(ApiResponse.Fail("Vui lòng chọn ít nhất một cửa hàng."));
		}

		List<int> storeIds = dto.StoreIds.Distinct().ToList();
		if (storeIds.Count != dto.StoreIds.Count || storeIds.Any(id => id <= 0))
		{
			return BadRequest(ApiResponse.Fail("Danh sách cửa hàng không hợp lệ."));
		}

		List<int> rawManagerIds = dto.ManagerEmployeeIds != null
			? dto.ManagerEmployeeIds.Distinct().ToList()
			: (dto.ManagerEmployeeId.HasValue ? new List<int> { dto.ManagerEmployeeId.Value } : new List<int>());
		if (rawManagerIds.Any(id => id <= 0))
		{
			return BadRequest(ApiResponse.Fail("Mã nhân viên quản lý không hợp lệ."));
		}
		List<int> targetManagerIds = rawManagerIds;

		string mode = (dto.Mode ?? "").Trim().ToLowerInvariant();
		if (string.IsNullOrEmpty(mode))
		{
			mode = targetManagerIds.Count > 0 ? "add" : "clear";
		}

		if (mode is not ("add" or "replace" or "remove" or "clear"))
		{
			return BadRequest(ApiResponse.Fail("Chế độ phân công không hợp lệ."));
		}
		if (mode != "clear" && targetManagerIds.Count == 0)
		{
			return BadRequest(ApiResponse.Fail("Vui lòng chọn ít nhất một quản lý."));
		}

		List<Store> stores = await _db.Stores
			.Include(s => s.StoreManagers)
			.Where(s => storeIds.Contains(s.Id))
			.ToListAsync();
		if (stores.Count != storeIds.Count)
		{
			List<int> missingIds = storeIds.Except(stores.Select(s => s.Id)).ToList();
			return NotFound(ApiResponse.Fail($"Không tìm thấy cửa hàng: {string.Join(", ", missingIds)}."));
		}

		List<Employee> targetManagers = new List<Employee>();
		if (mode is "add" or "replace")
		{
			var (validated, err) = await StoreManagerSync.ValidateManagersAsync(_db, targetManagerIds);
			if (err != null)
			{
				return BadRequest(ApiResponse.Fail(err));
			}
			targetManagers = validated;
		}
		else if (mode == "remove")
		{
			targetManagers = await _db.Employees.Where(e => targetManagerIds.Contains(e.Id)).ToListAsync();
		}

		await using var transaction = await _db.Database.BeginTransactionAsync();
		DateTime now = DateTime.UtcNow;

		if (mode == "add")
		{
			var (_, err) = await StoreManagerSync.AddManagersToStoresAsync(_db, stores, targetManagerIds);
			if (err != null)
			{
				return BadRequest(ApiResponse.Fail(err));
			}
		}
		else if (mode == "replace")
		{
			foreach (Store store in stores)
			{
				string? err = await StoreManagerSync.SetStoreManagersAsync(_db, store, targetManagerIds);
				if (err != null)
				{
					return BadRequest(ApiResponse.Fail(err));
				}
				store.UpdatedAt = now;
			}
		}
		else if (mode == "remove")
		{
			await StoreManagerSync.RemoveManagersFromStoresAsync(_db, stores, targetManagerIds);
		}
		else
		{
			await StoreManagerSync.ClearStoresManagersAsync(_db, stores);
		}

		await _db.SaveChangesAsync();
		await transaction.CommitAsync();

		string managerName = mode == "clear"
			? "Không có quản lý"
			: (targetManagers.Count > 0 ? string.Join(", ", targetManagers.Select(m => m.FullName)) : "Quản lý");

		string message = mode switch
		{
			"add" => $"Đã thêm {managerName} quản lý {stores.Count} cửa hàng.",
			"replace" => $"Đã đặt {managerName} làm quản lý cho {stores.Count} cửa hàng.",
			"remove" => $"Đã gỡ {managerName} khỏi {stores.Count} cửa hàng.",
			_ => $"Đã bỏ phân công toàn bộ quản lý cho {stores.Count} cửa hàng."
		};

		int? firstManagerId = mode == "clear" || targetManagerIds.Count == 0 ? null : targetManagerIds[0];

		return Ok(ApiResponse<object>.Ok(new
		{
			updatedCount = stores.Count,
			mode,
			managerEmployeeId = firstManagerId,
			managerEmployeeIds = mode == "clear" ? new List<int>() : targetManagerIds,
			managerName
		}, message));
	}

	[HttpGet("managers/{employeeId:int}/stores")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> GetManagerStores(int employeeId)
	{
		if (employeeId <= 0)
		{
			return BadRequest(ApiResponse.Fail("Mã nhân viên không hợp lệ."));
		}

		List<int> storeIds = await _db.Stores
			.Where(s => s.StoreManagers.Any(sm => sm.EmployeeId == employeeId) || s.ManagerEmployeeId == employeeId)
			.Select(s => s.Id)
			.Distinct()
			.OrderBy(id => id)
			.ToListAsync();

		return Ok(ApiResponse<object>.Ok(new
		{
			employeeId,
			storeIds
		}));
	}

	[HttpPut("managers/{employeeId:int}/stores")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> SetManagerStores(int employeeId, [FromBody] SetManagerStoresDto dto)
	{
		if (dto == null)
		{
			return BadRequest(ApiResponse.Fail("Dữ liệu không hợp lệ."));
		}

		await using var transaction = await _db.Database.BeginTransactionAsync();
		var (manager, managedCount, error) = await StoreManagerSync.SetManagerStoresAsync(_db, employeeId, dto.StoreIds ?? new List<int>());
		if (error != null)
		{
			return BadRequest(ApiResponse.Fail(error));
		}

		await _db.SaveChangesAsync();
		await transaction.CommitAsync();

		List<int> distinctIds = (dto.StoreIds ?? new List<int>()).Distinct().ToList();
		string message = managedCount > 0
			? $"Đã cập nhật {managedCount} cửa hàng phụ trách cho {manager!.FullName}."
			: $"Đã gỡ quyền phụ trách cửa hàng của {manager!.FullName}.";

		return Ok(ApiResponse<object>.Ok(new
		{
			employeeId,
			storeIds = distinctIds,
			managedCount
		}, message));
	}

	[HttpPatch("{id:int}/toggle-active")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> ToggleActive(int id)
	{
		Store store = await _db.Stores.FindAsync(id);
		if (store == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy cửa hàng."));
		}
		store.IsActive = !store.IsActive;
		store.UpdatedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok(store.IsActive ? "Đã kích hoạt." : "Đã vô hiệu hóa."));
	}

	[HttpGet("{id:int}/employees")]
	public async Task<IActionResult> GetEmployees(int id)
	{
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(id)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền xem cửa hàng này."));
		}
		return Ok(ApiResponse<object>.Ok(await (from es in _db.EmployeeStores.Where((EmployeeStore es) => es.StoreId == id).Include((EmployeeStore es) => es.Employee).ThenInclude((Employee e) => e.User)
			select new
			{
				es.Employee.Id,
				es.Employee.EmployeeCode,
				es.Employee.FullName,
				es.Employee.User.Role,
				es.Employee.IsActive
			}).ToListAsync()));
	}

	[HttpPost("{id:int}/employees")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> AssignEmployee(int id, [FromBody] AssignEmployeeDto dto)
	{
		if (await _db.EmployeeStores.AnyAsync((EmployeeStore es) => es.StoreId == id && es.EmployeeId == dto.EmployeeId))
		{
			return BadRequest(ApiResponse.Fail("Nhân viên đã được gán vào cửa hàng này."));
		}
		_db.EmployeeStores.Add(new EmployeeStore
		{
			StoreId = id,
			EmployeeId = dto.EmployeeId
		});
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Gán nhân viên thành công."));
	}

	[HttpDelete("{id:int}/employees/{employeeId:int}")]
	[Authorize(Roles = "Admin")]
	public async Task<IActionResult> RemoveEmployee(int id, int employeeId)
	{
		EmployeeStore es = await _db.EmployeeStores.FirstOrDefaultAsync((EmployeeStore x) => x.StoreId == id && x.EmployeeId == employeeId);
		if (es == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy."));
		}
		_db.EmployeeStores.Remove(es);
		await _db.SaveChangesAsync();
		return Ok(ApiResponse.Ok("Đã gỡ nhân viên."));
	}

	[HttpPost("{id:int}/regenerate-qr-key")]
	[Authorize(Roles = "Admin,Manager")]
	public async Task<IActionResult> RegenerateQrKey(int id)
	{
		UserStoreScope userStoreScope = new UserStoreScope(_db, base.User);
		if (!(await userStoreScope.CanAccessStoreAsync(id)))
		{
			return StatusCode(403, ApiResponse.Fail("Không có quyền thao tác cửa hàng này."));
		}
		Store store = await _db.Stores.FindAsync(id);
		if (store == null)
		{
			return NotFound(ApiResponse.Fail("Không tìm thấy cửa hàng."));
		}
		store.QrSecretKey = StoreQrSchemaEnsure.GenerateStoreKey();
		store.UpdatedAt = DateTime.UtcNow;
		await _db.SaveChangesAsync();
		return Ok(ApiResponse<string>.Ok(store.QrSecretKey, "Đã tạo mã Store Key mới cho POS."));
	}
}
