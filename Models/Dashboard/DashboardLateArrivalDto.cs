namespace WorkforceManagement.Api.Models.Dashboard;

public class DashboardLateArrivalDto
{
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = "";
    public int StoreId { get; set; }
    public string StoreName { get; set; } = "";
    public string ScheduledStart { get; set; } = "";
    public string ActualCheckIn { get; set; } = "";
}
