using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

/// <summary>Đồng bộ Stores.ManagerEmployeeId ↔ Employees.PrimaryStoreId / EmployeeStores.</summary>
public static class StoreManagerSync
{
	/// <summary>Gán QL trên trang Cửa hàng.</summary>
	public static async Task<string?> AssignManagerAsync(AppDbContext db, Store store, int? managerEmployeeId)
	{
		int? previousManagerId = store.ManagerEmployeeId;

		if (!managerEmployeeId.HasValue || managerEmployeeId.Value <= 0)
		{
			store.ManagerEmployeeId = null;
			if (previousManagerId.HasValue)
			{
				await RefreshPrimaryStoreAfterRemovedFromStoreAsync(db, previousManagerId.Value, store.Id);
			}
			return null;
		}

		Employee emp = await db.Employees.Include((Employee e) => e.User)
			.FirstOrDefaultAsync((Employee e) => e.Id == managerEmployeeId.Value);
		if (emp == null)
		{
			return "Không tìm thấy nhân viên quản lý.";
		}
		if (emp.User?.Role != "Manager")
		{
			return "Chỉ có thể gán tài khoản vai trò Quản lý.";
		}

		foreach (Store item in await db.Stores
			.Where((Store s) => s.ManagerEmployeeId == (int?)emp.Id && s.Id != store.Id)
			.ToListAsync())
		{
			item.ManagerEmployeeId = null;
		}

		if (previousManagerId.HasValue && previousManagerId.Value != emp.Id)
		{
			await RemoveStoreLinkAsync(db, store.Id, previousManagerId.Value);
			await RefreshPrimaryStoreAfterRemovedFromStoreAsync(db, previousManagerId.Value, store.Id);
		}

		store.ManagerEmployeeId = emp.Id;

		List<EmployeeStore> otherLinks = await db.EmployeeStores
			.Where((EmployeeStore es) => es.EmployeeId == emp.Id && es.StoreId != store.Id)
			.ToListAsync();
		db.EmployeeStores.RemoveRange(otherLinks);

		if (!await db.EmployeeStores.AnyAsync((EmployeeStore es) => es.StoreId == store.Id && es.EmployeeId == emp.Id))
		{
			db.EmployeeStores.Add(new EmployeeStore
			{
				StoreId = store.Id,
				EmployeeId = emp.Id,
				AssignedAt = DateTime.UtcNow
			});
		}

		emp.PrimaryStoreId = store.Id;
		emp.UpdatedAt = DateTime.UtcNow;
		return null;
	}

	/// <summary>Gán / đổi CH chính của QL trên trang Nhân viên.</summary>
	public static async Task SyncManagerPrimaryStoreAsync(AppDbContext db, int employeeId, int primaryStoreId)
	{
		Employee employee = await db.Employees.Include((Employee e) => e.User)
			.FirstOrDefaultAsync((Employee e) => e.Id == employeeId);
		if (employee?.User?.Role != "Manager")
		{
			return;
		}

		Store store = await db.Stores.FindAsync(primaryStoreId);
		if (store == null)
		{
			return;
		}

		foreach (Store item in await db.Stores
			.Where((Store s) => s.ManagerEmployeeId == (int?)employee.Id && s.Id != store.Id)
			.ToListAsync())
		{
			item.ManagerEmployeeId = null;
		}

		store.ManagerEmployeeId = employee.Id;
		store.UpdatedAt = DateTime.UtcNow;
	}

	private static async Task RemoveStoreLinkAsync(AppDbContext db, int storeId, int employeeId)
	{
		EmployeeStore link = await db.EmployeeStores
			.FirstOrDefaultAsync((EmployeeStore es) => es.StoreId == storeId && es.EmployeeId == employeeId);
		if (link != null)
		{
			db.EmployeeStores.Remove(link);
		}
	}

	private static async Task RefreshPrimaryStoreAfterRemovedFromStoreAsync(AppDbContext db, int employeeId, int storeId)
	{
		Employee emp = await db.Employees.FindAsync(employeeId);
		if (emp == null || emp.PrimaryStoreId != storeId)
		{
			return;
		}

		emp.PrimaryStoreId = await db.EmployeeStores
			.Where((EmployeeStore es) => es.EmployeeId == employeeId && es.StoreId != storeId)
			.OrderBy((EmployeeStore es) => es.StoreId)
			.Select((EmployeeStore es) => (int?)es.StoreId)
			.FirstOrDefaultAsync();
		emp.UpdatedAt = DateTime.UtcNow;
	}
}
