using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace WorkforceManagement.Api.Services;

/// <summary>
/// Hết hạn xác nhận phiếu lương → tự đánh dấu đúng (AutoConfirmed).
/// </summary>
public class AutoConfirmPayslipService : BackgroundService
{
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly ILogger<AutoConfirmPayslipService> _logger;

	public AutoConfirmPayslipService(IServiceScopeFactory scopeFactory, ILogger<AutoConfirmPayslipService> logger)
	{
		_scopeFactory = scopeFactory;
		_logger = logger;
	}

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
		catch { return; }

		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				using var scope = _scopeFactory.CreateScope();
				var svc = scope.ServiceProvider.GetRequiredService<PayrollService>();
				int n = await svc.AutoConfirmExpiredAsync();
				if (n > 0)
					_logger.LogInformation("AutoConfirmPayslip: đã tự xác nhận {Count} dòng phiếu lương.", n);
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "AutoConfirmPayslipService lỗi.");
			}

			try { await Task.Delay(TimeSpan.FromHours(1), stoppingToken); }
			catch { break; }
		}
	}
}
