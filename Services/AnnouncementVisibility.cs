using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

internal static class AnnouncementVisibility
{
    internal static async Task<IQueryable<Announcement>> QueryAsync(AppDbContext db, ClaimsPrincipal principal, bool activeOnly)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            throw new TrainingException(403, "Tài khoản không hợp lệ.");
        var user = await db.Users.AsNoTracking().Include(u => u.Employee).SingleOrDefaultAsync(u => u.Id == userId);
        if (user == null || !user.IsActive || user.Employee is { IsActive: false })
            throw new TrainingException(403, "Tài khoản đã bị vô hiệu hóa.");
        var query = db.Announcements.AsNoTracking();
        if (user.Role == "Admin") return activeOnly ? query.Where(a => a.IsActive) : query;
        if (user.Role is not ("Manager" or "Employee") || user.Employee == null)
            throw new TrainingException(403, "Cần tài khoản nhân viên đang hoạt động.");
        var employeeClaim = principal.FindFirstValue("employeeId");
        if (employeeClaim != null && (!int.TryParse(employeeClaim, out var claimedId) || claimedId != user.Employee.Id))
            throw new TrainingException(403, "Thông tin nhân viên trong phiên đăng nhập không còn hợp lệ.");
        var employeeId = user.Employee.Id;
        var storeIds = await db.EmployeeStores.Where(es => es.EmployeeId == employeeId).Select(es => es.StoreId).ToListAsync();
        if (user.Role == "Manager")
        {
            var managed = await db.Stores.Where(s => s.IsActive &&
                (s.ManagerEmployeeId == employeeId || s.StoreManagers.Any(sm => sm.EmployeeId == employeeId)))
                .Select(s => s.Id).ToListAsync();
            storeIds.AddRange(managed);
        }
        return query.Where(a => a.IsActive && (a.Scope == "AllStores" || a.AnnouncementStores.Any(s => storeIds.Contains(s.StoreId))));
    }
}
