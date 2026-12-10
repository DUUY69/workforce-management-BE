using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

public static class StoreQrSchemaEnsure
{
	public static async Task EnsureAsync(IServiceProvider services)
	{
		using var scope = services.CreateScope();
		var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
		try
		{
			var provider = db.Database.ProviderName ?? "";
			if (provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
			{
				await db.Database.ExecuteSqlRawAsync(@"
IF COL_LENGTH('dbo.Stores', 'QrSecretKey') IS NULL
BEGIN
    ALTER TABLE dbo.Stores ADD QrSecretKey NVARCHAR(100) NULL;
END
");
			}
			else if (provider.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) || provider.Contains("Postgre", StringComparison.OrdinalIgnoreCase))
			{
				await db.Database.ExecuteSqlRawAsync(@"
ALTER TABLE ""Stores"" ADD COLUMN IF NOT EXISTS ""QrSecretKey"" VARCHAR(100) NULL;
");
			}

			// Gán QrSecretKey cho các cửa hàng chưa có
			var storesWithoutKey = await db.Stores.Where(s => string.IsNullOrEmpty(s.QrSecretKey)).ToListAsync();
			if (storesWithoutKey.Count > 0)
			{
				foreach (var store in storesWithoutKey)
				{
					store.QrSecretKey = GenerateStoreKey();
				}
				await db.SaveChangesAsync();
			}
		}
		catch (Exception ex)
		{
			Console.WriteLine($"[StoreQrSchemaEnsure] skipped/failed: {ex.Message}");
		}
	}

	public static string GenerateStoreKey()
	{
		return "wf_store_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
	}
}
