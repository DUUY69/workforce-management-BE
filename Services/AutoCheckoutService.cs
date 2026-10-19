using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

/// <summary>
/// Tự chốt ca (check-out) cho các bản ghi chấm công bằng khuôn mặt:
/// khi camera không còn thấy mặt nhân viên quá "FaceAi:AutoCheckoutGraceMinutes",
/// lấy mốc thời gian thấy mặt cuối cùng (LastSeenAt) làm giờ tan ca.
/// Nhân viên KHÔNG cần bấm nút kết thúc ca.
/// </summary>
public class AutoCheckoutService : BackgroundService
{
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly IConfiguration _config;
	private readonly ILogger<AutoCheckoutService> _logger;

	public AutoCheckoutService(IServiceScopeFactory scopeFactory, IConfiguration config, ILogger<AutoCheckoutService> logger)
	{
		_scopeFactory = scopeFactory;
		_config = config;
		_logger = logger;
	}

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		// Chờ một chút sau khi app khởi động
		try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); } catch { return; }

		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				await FinalizeStaleShiftsAsync(stoppingToken);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "AutoCheckoutService lỗi khi chốt ca.");
			}

			try { await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken); }
			catch { break; }
		}
	}

	private async Task FinalizeStaleShiftsAsync(CancellationToken ct)
	{
		int graceMinutes = _config.GetValue<int?>("FaceAi:AutoCheckoutGraceMinutes") ?? 30;
		DateTime cutoff = DateTime.Now.AddMinutes(-graceMinutes);

		using var scope = _scopeFactory.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

		var candidates = await db.Attendances
			.Where(a => a.ReviewStatus == "Open"
				&& a.IsFaceCheckin
				&& a.LastSeenAt.HasValue
				&& a.LastSeenAt.Value < cutoff)
			.ToListAsync(ct);

		if (candidates.Count == 0)
		{
			return;
		}

		foreach (var a in candidates)
		{
			var lastSeen = a.LastSeenAt!.Value;
			var checkoutTime = TimeOnly.FromDateTime(lastSeen);
			// Không để giờ ra sớm hơn giờ vào
			if (a.ActualCheckIn.HasValue && checkoutTime < a.ActualCheckIn.Value)
			{
				checkoutTime = a.ActualCheckIn.Value;
			}
			a.ActualCheckOut = checkoutTime;
			a.ReviewStatus = "PendingReview";
			a.UpdatedAt = DateTime.UtcNow;
		}

		await db.SaveChangesAsync(ct);
		_logger.LogInformation("AutoCheckoutService: đã tự chốt {Count} ca (không còn thấy mặt > {Grace} phút).", candidates.Count, graceMinutes);
	}
}
