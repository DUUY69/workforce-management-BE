namespace WorkforceManagement.Api.Data;

public class SalaryChangeRequest
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int StoreIdAtSubmission { get; set; }
    public string Kind { get; set; } = "Raise";
    public int SalaryGradeId { get; set; }
    public string GradeCodeSnapshot { get; set; } = "";
    public decimal ProposedBaseSalaryPerHour { get; set; }
    public string ProposedSalaryType { get; set; } = "Hourly";
    public decimal ProposedCoefficient { get; set; } = 1m;
    public DateOnly EffectiveFrom { get; set; }
    // Full salary timeline fingerprint detects edits, insertions and deletions while pending.
    public string BaselineFingerprint { get; set; } = "";
    public int? BaselineSalaryCoefficientId { get; set; }
    public DateOnly? PreviousEffectiveFrom { get; set; }
    public decimal? PreviousBaseSalaryPerHour { get; set; }
    public string? PreviousSalaryType { get; set; }
    public decimal? PreviousCoefficient { get; set; }
    public int MinTenureMonthsSnapshot { get; set; }
    public decimal MinWorkedHoursSnapshot { get; set; }
    public int TenureMonthsAtSubmission { get; set; }
    public decimal WorkedHoursAtSubmission { get; set; }
    public string Reason { get; set; } = "";
    public int RequestedByUserId { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public Guid ClientRequestId { get; set; }
    public string Status { get; set; } = "Pending";
    public int? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }
    public int? AppliedSalaryCoefficientId { get; set; }
    public Employee Employee { get; set; } = null!;
    public Store Store { get; set; } = null!;
    public SalaryGrade SalaryGrade { get; set; } = null!;
    public User RequestedBy { get; set; } = null!;
    public User? ReviewedBy { get; set; }
    public SalaryCoefficient? AppliedSalaryCoefficient { get; set; }
}
