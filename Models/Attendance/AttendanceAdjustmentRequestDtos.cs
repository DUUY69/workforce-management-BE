using System;
using System.ComponentModel.DataAnnotations;

namespace WorkforceManagement.Api.Models.Attendance;

public class AttendanceAdjustmentRequestDto
{
    public int Id { get; set; }
    public string RequestType { get; set; } = "EditTime";
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public int StoreId { get; set; }
    public string StoreName { get; set; } = "";
    public string WorkDate { get; set; } = "";
    public int? ShiftRegistrationId { get; set; }
    public int? AttendanceId { get; set; }
    public int? AppliedAttendanceId { get; set; }

    public string? ScheduledStart { get; set; }
    public string? ScheduledEnd { get; set; }
    public string? ActualCheckIn { get; set; }
    public string? ActualCheckOut { get; set; }
    public string? OriginalCheckIn { get; set; }
    public string? OriginalCheckOut { get; set; }
    public string? OriginalReviewStatus { get; set; }

    public string ProposedCheckIn { get; set; } = "";
    public string ProposedCheckOut { get; set; } = "";
    public decimal ProposedHours { get; set; }

    public string? ApprovedCheckIn { get; set; }
    public string? ApprovedCheckOut { get; set; }
    public decimal? ApprovedHours { get; set; }

    public string Reason { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string RequestedByName { get; set; } = "";
    public DateTime RequestedAt { get; set; }
    public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
}

public class CreateAttendanceAdjustmentRequestDto
{
    [Required, StringLength(20)]
    public string RequestType { get; set; } = "EditTime";

    public int? ShiftRegistrationId { get; set; }

    public int? AttendanceId { get; set; }

    [Required]
    public string ProposedCheckIn { get; set; } = "";

    [Required]
    public string ProposedCheckOut { get; set; } = "";

    [Required, StringLength(2000)]
    public string Reason { get; set; } = "";
}

public class ApproveAttendanceAdjustmentRequestDto
{
    public string? CheckIn { get; set; }
    public string? CheckOut { get; set; }
    [StringLength(2000)]
    public string? ReviewNote { get; set; }
}

public class RejectAttendanceAdjustmentRequestDto
{
    [Required, StringLength(2000)]
    public string ReviewNote { get; set; } = "";
}
