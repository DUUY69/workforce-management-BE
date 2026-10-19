namespace WorkforceManagement.Api.Models.Dashboard;

public class DashboardUnderstaffedStoreDto
{
    public int StoreId { get; set; }
    public string StoreName { get; set; } = "";
    public int ApprovedCount { get; set; }
    public int RequiredCount { get; set; }
}
