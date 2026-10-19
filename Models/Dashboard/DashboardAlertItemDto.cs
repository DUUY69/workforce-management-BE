namespace WorkforceManagement.Api.Models.Dashboard;

public class DashboardAlertItemDto
{
	public string Level { get; set; } = "info";

	public string Message { get; set; } = "";

	public string? StoreName { get; set; }

	public int? StoreId { get; set; }

	/// <summary>missing_checkin | pending_review | flagged | understaffed | forgot_checkout</summary>
	public string? Action { get; set; }
}
