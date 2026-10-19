using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

public class EmployeeStorePendingChangeService
{
	private readonly AppDbContext _db;

	public EmployeeStorePendingChangeService(AppDbContext db)
	{
		_db = db;
	}

	/// <summary>
	/// Apply pending store changes that are due
	/// Thường chạy vào đầu mỗi tháng (via cron job hoặc manual trigger)
	/// </summary>
	public async Task<int> ApplyPendingChangesAsync()
	{
		// Lấy tất cả pending changes mà ApplyDate <= hôm nay
		List<EmployeeStorePendingChange> dueChanges = await _db.EmployeeStorePendingChanges
			.Where(p => !p.IsApplied && p.ApplyDate <= DateTime.UtcNow.Date)
			.Include(p => p.Employee)
			.ThenInclude(e => e.EmployeeStores)
			.ToListAsync();

		int count = 0;
		foreach (EmployeeStorePendingChange change in dueChanges)
		{
			try
			{
				// Xoá EmployeeStores cũ
				List<EmployeeStore> oldStores = change.Employee.EmployeeStores.ToList();
				_db.EmployeeStores.RemoveRange(oldStores);

				// Thêm EmployeeStore mới
				_db.EmployeeStores.Add(new EmployeeStore
				{
					EmployeeId = change.EmployeeId,
					StoreId = change.NewPrimaryStoreId
				});

				// Cập nhật Employee.PrimaryStoreId
				change.Employee.PrimaryStoreId = change.NewPrimaryStoreId;
				change.Employee.UpdatedAt = DateTime.UtcNow;

				// Đánh dấu pending change là đã áp dụng
				change.IsApplied = true;
				change.AppliedAt = DateTime.UtcNow;

				await _db.SaveChangesAsync();
				count++;
			}
			catch (Exception ex)
			{
				System.Diagnostics.Debug.WriteLine($"Lỗi áp dụng pending change {change.Id}: {ex.Message}");
				// Continue với pending change tiếp theo thay vì dừng lại
			}
		}

		return count;
	}

	/// <summary>
	/// Lấy danh sách pending changes chưa áp dụng
	/// </summary>
	public async Task<List<EmployeeStorePendingChange>> GetPendingChangesAsync()
	{
		return await _db.EmployeeStorePendingChanges
			.Where(p => !p.IsApplied)
			.Include(p => p.Employee)
			.OrderBy(p => p.ApplyDate)
			.ToListAsync();
	}

	/// <summary>
	/// Xoá pending change (cancel thay đổi)
	/// </summary>
	public async Task<bool> CancelPendingChangeAsync(int changeId)
	{
		EmployeeStorePendingChange? change = await _db.EmployeeStorePendingChanges
			.FirstOrDefaultAsync(p => p.Id == changeId && !p.IsApplied);

		if (change == null)
			return false;

		_db.EmployeeStorePendingChanges.Remove(change);
		await _db.SaveChangesAsync();
		return true;
	}
}
