using System;

namespace WorkforceManagement.Api.Data;

public class AttendanceAdjustmentRequest
{
    public int Id { get; set; }
    public string RequestType { get; set; } = "EditTime";
    public int EmployeeId { get; set; }
    public int StoreId { get; set; }
    public DateOnly WorkDate { get; set; }
    public int? ShiftRegistrationId { get; set; }
    public int? AttendanceId { get; set; }
    public int? AppliedAttendanceId { get; set; }

    public TimeOnly? ScheduledStart { get; set; }
    public TimeOnly? ScheduledEnd { get; set; }
    public TimeOnly? ActualCheckIn { get; set; }
    public TimeOnly? ActualCheckOut { get; set; }
    public TimeOnly? OriginalCheckIn { get; set; }
    public TimeOnly? OriginalCheckOut { get; set; }
    public string? OriginalReviewStatus { get; set; }

    public TimeOnly ProposedCheckIn { get; set; }
    public TimeOnly ProposedCheckOut { get; set; }
    public TimeOnly? ApprovedCheckIn { get; set; }
    public TimeOnly? ApprovedCheckOut { get; set; }
    public string Reason { get; set; } = "";

    public string Status { get; set; } = "Pending";
    public int RequestedByUserId { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public int? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }

    public Employee Employee { get; set; } = null!;
    public Store Store { get; set; } = null!;
    public User RequestedBy { get; set; } = null!;
    public User? ReviewedBy { get; set; }
}
