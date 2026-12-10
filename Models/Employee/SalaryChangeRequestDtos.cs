using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace WorkforceManagement.Api.Models.Employee;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CreateSalaryChangeRequestDto
{
    [Range(1, int.MaxValue)] public int SalaryGradeId { get; set; }
    [Required] public string EffectiveFrom { get; set; } = "";
    [Required, StringLength(2000)] public string Reason { get; set; } = "";
    public Guid ClientRequestId { get; set; }
}

public class ReviewSalaryChangeRequestDto
{
    [Required, StringLength(2000)] public string Reason { get; set; } = "";
}

public class SalaryChangeRequestDto
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public int StoreId { get; set; }
    public string StoreName { get; set; } = "";
    public string Kind { get; set; } = "";
    public string GradeCode { get; set; } = "";
    public int? BaselineSalaryCoefficientId { get; set; }
    public string? PreviousEffectiveFrom { get; set; }
    public decimal? PreviousBaseSalaryPerHour { get; set; }
    public string? PreviousSalaryType { get; set; }
    public decimal? PreviousCoefficient { get; set; }
    public decimal ProposedBaseSalaryPerHour { get; set; }
    public string ProposedSalaryType { get; set; } = "";
    public decimal ProposedCoefficient { get; set; }
    public string EffectiveFrom { get; set; } = "";
    public string Reason { get; set; } = "";
    public string RequestedByName { get; set; } = "";
    public DateTime RequestedAt { get; set; }
    public string Status { get; set; } = "";
    public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }
    public int? AppliedSalaryCoefficientId { get; set; }
    public int MinTenureMonths { get; set; }
    public decimal MinWorkedHours { get; set; }
    public int TenureMonthsAtSubmission { get; set; }
    public decimal WorkedHoursAtSubmission { get; set; }
}
