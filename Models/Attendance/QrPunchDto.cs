namespace WorkforceManagement.Api.Models.Attendance;

public class QrPunchDto
{
	public string QrToken { get; set; } = "";

	public int? ShiftRegistrationId { get; set; }

	public string? WorkDate { get; set; }

	public string? Action { get; set; }
}
