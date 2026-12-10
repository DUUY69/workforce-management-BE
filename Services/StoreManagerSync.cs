using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

/// <summary>Gán quyền quản lý cửa hàng (nhiều quản lý - nhiều cửa hàng), độc lập với cửa hàng làm việc của nhân viên.</summary>
public static class StoreManagerSync
{
	public static async Task<(List<Employee> Managers, string? Error)> ValidateManagersAsync(
		AppDbContext db,
		IEnumerable<int> managerEmployeeIds)
	{
		List<int> requestedIds = managerEmployeeIds?.Distinct().ToList() ?? new List<int>();
		if (requestedIds.Count == 0)
		{
			return (new List<Employee>(), null);
		}
		if (requestedIds.Any(id => id <= 0))
		{
			return (new List<Employee>(), "Mã nhân viên quản lý không hợp lệ.");
		}

		List<Employee> employees = await db.Employees
			.Include(e => e.User)
			.Where(e => requestedIds.Contains(e.Id))
			.ToListAsync();

		if (employees.Count != requestedIds.Count)
		{
			return (new List<Employee>(), "Không tìm thấy nhân viên quản lý.");
		}
		if (employees.Any(e => e.User?.Role != "Manager"))
		{
			return (new List<Employee>(), "Chỉ có thể gán tài khoản vai trò Quản lý.");
		}
		if (employees.Any(e => !e.IsActive || !e.User!.IsActive))
		{
			return (new List<Employee>(), "Nhân viên hoặc tài khoản quản lý đã bị vô hiệu hóa.");
		}

		Dictionary<int, Employee> byId = employees.ToDictionary(e => e.Id);
		List<Employee> ordered = requestedIds.Select(id => byId[id]).ToList();
		return (ordered, null);
	}

	public static void SyncLegacyManagerColumn(Store store)
	{
		store.ManagerEmployeeId = store.StoreManagers
			.OrderBy(sm => sm.AssignedAt)
			.ThenBy(sm => sm.EmployeeId)
			.Select(sm => (int?)sm.EmployeeId)
			.FirstOrDefault();
	}

	/// <summary>Gán danh sách quản lý cho 1 cửa hàng (thay thế danh sách hiện tại).</summary>
	public static async Task<string?> SetStoreManagersAsync(
		AppDbContext db,
		Store store,
		IEnumerable<int> managerEmployeeIds)
	{
		List<int> targetIds = managerEmployeeIds?.Where(id => id > 0).Distinct().ToList() ?? new List<int>();
		if (managerEmployeeIds != null && managerEmployeeIds.Any(id => id <= 0))
		{
			return "Mã nhân viên quản lý không hợp lệ.";
		}

		var (_, error) = await ValidateManagersAsync(db, targetIds);
		if (error != null)
		{
			return error;
		}

		if (store.Id > 0 && !db.Entry(store).Collection(s => s.StoreManagers).IsLoaded)
		{
			await db.Entry(store).Collection(s => s.StoreManagers).LoadAsync();
		}

		HashSet<int> targetSet = targetIds.ToHashSet();
		List<StoreManager> toRemove = store.StoreManagers
			.Where(sm => !targetSet.Contains(sm.EmployeeId))
			.ToList();
		if (toRemove.Count > 0)
		{
			foreach (StoreManager rm in toRemove)
			{
				store.StoreManagers.Remove(rm);
			}
			db.StoreManagers.RemoveRange(toRemove);
		}

		HashSet<int> existingIds = store.StoreManagers.Select(sm => sm.EmployeeId).ToHashSet();
		DateTime now = DateTime.UtcNow;
		foreach (int empId in targetIds)
		{
			if (!existingIds.Contains(empId))
			{
				store.StoreManagers.Add(new StoreManager
				{
					StoreId = store.Id,
					EmployeeId = empId,
					AssignedAt = now
				});
			}
		}

		SyncLegacyManagerColumn(store);
		return null;
	}

	/// <summary>Tương thích ngược cho thao tác gán đơn lẻ 1 quản lý.</summary>
	public static Task<string?> AssignManagerAsync(AppDbContext db, Store store, int? managerEmployeeId)
	{
		if (!managerEmployeeId.HasValue)
		{
			return SetStoreManagersAsync(db, store, Array.Empty<int>());
		}
		if (managerEmployeeId.Value <= 0)
		{
			return Task.FromResult<string?>("Mã nhân viên quản lý không hợp lệ.");
		}
		return SetStoreManagersAsync(db, store, new[] { managerEmployeeId.Value });
	}

	public static async Task<(List<Employee> Managers, string? Error)> AddManagersToStoresAsync(
		AppDbContext db,
		List<Store> stores,
		IEnumerable<int> managerEmployeeIds)
	{
		List<int> targetIds = managerEmployeeIds?.Where(id => id > 0).Distinct().ToList() ?? new List<int>();
		if (targetIds.Count == 0)
		{
			return (new List<Employee>(), "Vui lòng chọn ít nhất một quản lý.");
		}

		var (managers, error) = await ValidateManagersAsync(db, targetIds);
		if (error != null)
		{
			return (managers, error);
		}

		DateTime now = DateTime.UtcNow;
		foreach (Store store in stores)
		{
			if (!db.Entry(store).Collection(s => s.StoreManagers).IsLoaded)
			{
				await db.Entry(store).Collection(s => s.StoreManagers).LoadAsync();
			}

			HashSet<int> existing = store.StoreManagers.Select(sm => sm.EmployeeId).ToHashSet();
			foreach (int empId in targetIds)
			{
				if (!existing.Contains(empId))
				{
					store.StoreManagers.Add(new StoreManager
					{
						StoreId = store.Id,
						EmployeeId = empId,
						AssignedAt = now
					});
				}
			}

			SyncLegacyManagerColumn(store);
			store.UpdatedAt = now;
		}

		return (managers, null);
	}

	public static async Task RemoveManagersFromStoresAsync(
		AppDbContext db,
		List<Store> stores,
		IEnumerable<int> managerEmployeeIds)
	{
		HashSet<int> removeSet = managerEmployeeIds?.Where(id => id > 0).ToHashSet() ?? new HashSet<int>();
		if (removeSet.Count == 0)
		{
			return;
		}

		DateTime now = DateTime.UtcNow;
		foreach (Store store in stores)
		{
			if (!db.Entry(store).Collection(s => s.StoreManagers).IsLoaded)
			{
				await db.Entry(store).Collection(s => s.StoreManagers).LoadAsync();
			}

			List<StoreManager> toRemove = store.StoreManagers
				.Where(sm => removeSet.Contains(sm.EmployeeId))
				.ToList();
			foreach (StoreManager rm in toRemove)
			{
				store.StoreManagers.Remove(rm);
			}
			if (toRemove.Count > 0)
			{
				db.StoreManagers.RemoveRange(toRemove);
			}

			SyncLegacyManagerColumn(store);
			store.UpdatedAt = now;
		}
	}

	public static async Task ClearStoresManagersAsync(AppDbContext db, List<Store> stores)
	{
		DateTime now = DateTime.UtcNow;
		foreach (Store store in stores)
		{
			if (!db.Entry(store).Collection(s => s.StoreManagers).IsLoaded)
			{
				await db.Entry(store).Collection(s => s.StoreManagers).LoadAsync();
			}

			List<StoreManager> all = store.StoreManagers.ToList();
			if (all.Count > 0)
			{
				store.StoreManagers.Clear();
				db.StoreManagers.RemoveRange(all);
			}

			store.ManagerEmployeeId = null;
			store.UpdatedAt = now;
		}
	}

	/// <summary>Cập nhật danh sách cửa hàng mà 1 quản lý phụ trách (không xóa các quản lý khác của những cửa hàng đó).</summary>
	public static async Task<(Employee? Manager, int ManagedCount, string? Error)> SetManagerStoresAsync(
		AppDbContext db,
		int employeeId,
		IEnumerable<int> storeIds)
	{
		var (managers, error) = await ValidateManagersAsync(db, new[] { employeeId });
		if (error != null)
		{
			return (null, 0, error);
		}
		Employee manager = managers[0];

		List<int> rawIds = storeIds?.ToList() ?? new List<int>();
		if (rawIds.Any(id => id <= 0))
		{
			return (null, 0, "Danh sách cửa hàng không hợp lệ.");
		}
		List<int> distinctStoreIds = rawIds.Distinct().ToList();

		if (distinctStoreIds.Count > 0)
		{
			int existingCount = await db.Stores.CountAsync(s => distinctStoreIds.Contains(s.Id));
			if (existingCount != distinctStoreIds.Count)
			{
				return (null, 0, "Có cửa hàng không tồn tại.");
			}
		}

		List<Store> affectedStores = await db.Stores
			.Include(s => s.StoreManagers)
			.Where(s =>
				distinctStoreIds.Contains(s.Id) ||
				s.StoreManagers.Any(sm => sm.EmployeeId == employeeId) ||
				s.ManagerEmployeeId == employeeId)
			.ToListAsync();

		HashSet<int> targetStoreSet = distinctStoreIds.ToHashSet();
		DateTime now = DateTime.UtcNow;

		foreach (Store store in affectedStores)
		{
			bool shouldManage = targetStoreSet.Contains(store.Id);
			StoreManager? existingLink = store.StoreManagers.FirstOrDefault(sm => sm.EmployeeId == employeeId);
			bool changed = false;

			if (shouldManage && existingLink == null)
			{
				store.StoreManagers.Add(new StoreManager
				{
					StoreId = store.Id,
					EmployeeId = employeeId,
					AssignedAt = now
				});
				changed = true;
			}
			else if (!shouldManage && existingLink != null)
			{
				store.StoreManagers.Remove(existingLink);
				db.StoreManagers.Remove(existingLink);
				changed = true;
			}

			int? previousLegacy = store.ManagerEmployeeId;
			SyncLegacyManagerColumn(store);
			if (changed || store.ManagerEmployeeId != previousLegacy)
			{
				store.UpdatedAt = now;
			}
		}

		return (manager, distinctStoreIds.Count, null);
	}

	/// <summary>Gỡ hoàn toàn quyền quản lý của 1 nhân viên khỏi mọi cửa hàng (vd khi hạ vai trò khỏi Manager).</summary>
	public static async Task RevokeManagerFromAllStoresAsync(AppDbContext db, int employeeId)
	{
		List<Store> stores = await db.Stores
			.Include(s => s.StoreManagers)
			.Where(s => s.StoreManagers.Any(sm => sm.EmployeeId == employeeId) || s.ManagerEmployeeId == employeeId)
			.ToListAsync();

		DateTime now = DateTime.UtcNow;
		foreach (Store store in stores)
		{
			List<StoreManager> toRemove = store.StoreManagers
				.Where(sm => sm.EmployeeId == employeeId)
				.ToList();
			foreach (StoreManager rm in toRemove)
			{
				store.StoreManagers.Remove(rm);
			}
			if (toRemove.Count > 0)
			{
				db.StoreManagers.RemoveRange(toRemove);
			}

			SyncLegacyManagerColumn(store);
			store.UpdatedAt = now;
		}
	}
}
