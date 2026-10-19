namespace WorkforceManagement.Api.Models.Dashboard;

public class DashboardForgotCheckoutDto
{
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = "";
    public int StoreId { get; set; }
    public string StoreName { get; set; } = "";
    public string CheckInTime { get; set; } = "";
    public string ScheduledEnd { get; set; } = "";
}
