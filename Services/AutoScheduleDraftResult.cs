using System;
using System.Collections.Generic;

namespace WorkforceManagement.Api.Services;

public class AutoScheduleDraftResult
{
    public int StoreId { get; set; }
    public string StoreName { get; set; } = "";
    public string DateFrom { get; set; } = "";
    public string DateTo { get; set; } = "";
    public int TotalRegistrations { get; set; }
    public int ProposedApprovedCount { get; set; }
    public int ProposedRejectedCount { get; set; }
    public int TotalUnderstaffedSlots { get; set; }
    public string SummaryMessage { get; set; } = "";
    public List<AutoScheduleSlotDraftItem> Slots { get; set; } = new();
    public List<AutoScheduleUnassignedItem> Unassigned { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

public class AutoScheduleSlotDraftItem
{
    public string WorkDate { get; set; } = "";
    public string SlotLabel { get; set; } = ""; // "Ca sáng" (06:00-14:00), "Ca chiều" (14:00-22:00)
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
    public int RequiredStaff { get; set; }
    public int AllocatedStaffCount { get; set; }
    public int Shortfall => Math.Max(0, RequiredStaff - AllocatedStaffCount);
    public bool IsUnderstaffed => Shortfall > 0;
    public List<AutoScheduleEmployeeAssignment> AssignedEmployees { get; set; } = new();
}

public class AutoScheduleEmployeeAssignment
{
    public int RegistrationId { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = "";
    public string Role { get; set; } = "";
    public string Reason { get; set; } = "";
}

public class AutoScheduleUnassignedItem
{
    public int RegistrationId { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = "";
    public string WorkDate { get; set; } = "";
    public string RequestedTime { get; set; } = "";
    public string Reason { get; set; } = "";
}
