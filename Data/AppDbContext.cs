using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace WorkforceManagement.Api.Data;

public class AppDbContext : DbContext
{
	public DbSet<TrainingContentBlock> TrainingContentBlocks => Set<TrainingContentBlock>();
    public DbSet<TrainingVideoProgress> TrainingVideoProgress => Set<TrainingVideoProgress>();
    public DbSet<TrainingMediaAsset> TrainingMediaAssets => Set<TrainingMediaAsset>();
    public DbSet<TrainingCourse> TrainingCourses => Set<TrainingCourse>();
	public DbSet<TrainingCourseRevision> TrainingCourseRevisions => Set<TrainingCourseRevision>();
	public DbSet<TrainingQuestion> TrainingQuestions => Set<TrainingQuestion>();
	public DbSet<TrainingOption> TrainingOptions => Set<TrainingOption>();
	public DbSet<TrainingDeliveryBatch> TrainingDeliveryBatches => Set<TrainingDeliveryBatch>();
	public DbSet<TrainingCourseAssignment> TrainingCourseAssignments => Set<TrainingCourseAssignment>();
	public DbSet<TrainingAssignmentStore> TrainingAssignmentStores => Set<TrainingAssignmentStore>();
	public DbSet<TrainingQuizDraftAnswer> TrainingQuizDraftAnswers => Set<TrainingQuizDraftAnswer>();
	public DbSet<TrainingQuizAttempt> TrainingQuizAttempts => Set<TrainingQuizAttempt>();
	public DbSet<TrainingQuizAttemptAnswer> TrainingQuizAttemptAnswers => Set<TrainingQuizAttemptAnswer>();
	public DbSet<TrainingAssignmentAdjustment> TrainingAssignmentAdjustments => Set<TrainingAssignmentAdjustment>();
	public DbSet<User> Users => Set<User>();

	public DbSet<Employee> Employees => Set<Employee>();

	public DbSet<Store> Stores => Set<Store>();

	public DbSet<StoreManager> StoreManagers => Set<StoreManager>();

	public DbSet<EmployeeStore> EmployeeStores => Set<EmployeeStore>();

	public DbSet<Shift> Shifts => Set<Shift>();

	public DbSet<ShiftRegistration> ShiftRegistrations => Set<ShiftRegistration>();

	public DbSet<Attendance> Attendances => Set<Attendance>();

	public DbSet<AttendanceAdjustmentRequest> AttendanceAdjustmentRequests => Set<AttendanceAdjustmentRequest>();

	public DbSet<SalaryCoefficient> SalaryCoefficients => Set<SalaryCoefficient>();

    public DbSet<SalaryChangeRequest> SalaryChangeRequests => Set<SalaryChangeRequest>();

	public DbSet<Payroll> Payrolls => Set<Payroll>();

	public DbSet<PayrollDetail> PayrollDetails => Set<PayrollDetail>();

	public DbSet<PayrollDetailAllowance> PayrollDetailAllowances => Set<PayrollDetailAllowance>();

	public DbSet<PayrollAuditLog> PayrollAuditLogs => Set<PayrollAuditLog>();

	public DbSet<Payment> Payments => Set<Payment>();

	public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

	public DbSet<SalaryGrade> SalaryGrades => Set<SalaryGrade>();

	public DbSet<Holiday> Holidays => Set<Holiday>();

	public DbSet<InsuranceRate> InsuranceRates => Set<InsuranceRate>();

	public DbSet<DeliveryAllowance> DeliveryAllowances => Set<DeliveryAllowance>();

	public DbSet<EmployeeInsurance> EmployeeInsurances => Set<EmployeeInsurance>();

	public DbSet<EmployeeInsuranceExpense> EmployeeInsuranceExpenses => Set<EmployeeInsuranceExpense>();

	public DbSet<EmployeeWorkExperience> EmployeeWorkExperiences => Set<EmployeeWorkExperience>();

	public DbSet<ShiftTemplate> ShiftTemplates => Set<ShiftTemplate>();

	public DbSet<Announcement> Announcements => Set<Announcement>();

	public DbSet<AnnouncementStore> AnnouncementStores => Set<AnnouncementStore>();

	public DbSet<SalaryRaiseRule> SalaryRaiseRules => Set<SalaryRaiseRule>();

	public DbSet<FaceRecognitionLog> FaceRecognitionLogs => Set<FaceRecognitionLog>();

	public DbSet<AssistantConversation> AssistantConversations => Set<AssistantConversation>();

	public DbSet<AssistantExecutionLog> AssistantExecutionLogs => Set<AssistantExecutionLog>();

	public DbSet<AssistantRuntimeLesson> AssistantRuntimeLessons => Set<AssistantRuntimeLesson>();

	public DbSet<CareerPageSection> CareerPageSections => Set<CareerPageSection>();

	public DbSet<JobPosting> JobPostings => Set<JobPosting>();

	public DbSet<JobApplication> JobApplications => Set<JobApplication>();

	public DbSet<CareerBlogPost> CareerBlogPosts => Set<CareerBlogPost>();

	public DbSet<EmployeeStorePendingChange> EmployeeStorePendingChanges => Set<EmployeeStorePendingChange>();

	public AppDbContext(DbContextOptions<AppDbContext> options)
		: base(options)
	{
	}

	protected override void OnModelCreating(ModelBuilder mb)
	{
        TrainingModel.Configure(mb, Database.IsSqlServer());
        TrainingContentModel.Configure(mb);
        mb.Entity<AttendanceAdjustmentRequest>(e =>
        {
            e.ToTable("AttendanceAdjustmentRequests", t => {
                t.HasCheckConstraint("CK_AttendanceAdjustmentRequests_Type", "\"RequestType\" IN ('ManualRecord', 'EditTime')");
                t.HasCheckConstraint("CK_AttendanceAdjustmentRequests_Status", "\"Status\" IN ('Pending', 'Approved', 'Rejected')");
            });
            e.Property(r => r.RequestType).HasMaxLength(20);
            e.Property(r => r.Status).HasMaxLength(20);
            e.Property(r => r.OriginalReviewStatus).HasMaxLength(20);
            e.Property(r => r.Reason).HasMaxLength(2000);
            e.Property(r => r.ReviewNote).HasMaxLength(2000);
            e.HasIndex(r => new { r.Status, r.RequestedAt, r.Id });
            e.HasIndex(r => new { r.StoreId, r.WorkDate, r.Status });
            e.HasIndex(r => new { r.EmployeeId, r.WorkDate });
            e.HasIndex(r => r.AttendanceId);
            e.HasOne(r => r.Employee).WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Store).WithMany().HasForeignKey(r => r.StoreId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.RequestedBy).WithMany().HasForeignKey(r => r.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.ReviewedBy).WithMany().HasForeignKey(r => r.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        mb.Entity<SalaryChangeRequest>(e =>
        {
            e.ToTable("SalaryChangeRequests", t => {
                t.HasCheckConstraint("CK_SalaryChangeRequests_State", "(\"Status\" = 'Pending' AND \"ReviewedByUserId\" IS NULL AND \"ReviewedAt\" IS NULL AND \"AppliedSalaryCoefficientId\" IS NULL AND \"RejectionReason\" IS NULL) OR (\"Status\" = 'Approved' AND \"ReviewedByUserId\" IS NOT NULL AND \"ReviewedAt\" IS NOT NULL AND \"AppliedSalaryCoefficientId\" IS NOT NULL AND \"RejectionReason\" IS NULL) OR (\"Status\" = 'Rejected' AND \"ReviewedByUserId\" IS NOT NULL AND \"ReviewedAt\" IS NOT NULL AND \"AppliedSalaryCoefficientId\" IS NULL AND \"RejectionReason\" IS NOT NULL)");
                t.HasCheckConstraint("CK_SalaryChangeRequests_Kind", "\"Kind\" IN ('Initial', 'Raise')");
            });
            e.Property(r => r.Kind).HasMaxLength(10);
            e.Property(r => r.Status).HasMaxLength(10);
            e.Property(r => r.GradeCodeSnapshot).HasMaxLength(100);
            e.Property(r => r.BaselineFingerprint).HasMaxLength(64);
            e.Property(r => r.ProposedSalaryType).HasMaxLength(20);
            e.Property(r => r.PreviousSalaryType).HasMaxLength(20);
            e.Property(r => r.Reason).HasMaxLength(2000);
            e.Property(r => r.RejectionReason).HasMaxLength(2000);
            e.Property(r => r.ProposedBaseSalaryPerHour).HasPrecision(18, 2);
            e.Property(r => r.PreviousBaseSalaryPerHour).HasPrecision(18, 2);
            e.Property(r => r.ProposedCoefficient).HasPrecision(18, 4);
            e.Property(r => r.PreviousCoefficient).HasPrecision(18, 4);
            e.Property(r => r.MinWorkedHoursSnapshot).HasPrecision(18, 4);
            e.Property(r => r.WorkedHoursAtSubmission).HasPrecision(18, 4);
            e.HasIndex(r => new { r.RequestedByUserId, r.ClientRequestId }).IsUnique();
            e.HasIndex(r => r.EmployeeId).IsUnique().HasFilter("\"Status\" = 'Pending'");
            e.HasIndex(r => new { r.Status, r.RequestedAt, r.Id });
            e.HasIndex(r => new { r.EmployeeId, r.RequestedAt });
            e.HasOne(r => r.Employee).WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Store).WithMany().HasForeignKey(r => r.StoreIdAtSubmission).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.SalaryGrade).WithMany().HasForeignKey(r => r.SalaryGradeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.RequestedBy).WithMany().HasForeignKey(r => r.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.ReviewedBy).WithMany().HasForeignKey(r => r.ReviewedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.AppliedSalaryCoefficient).WithMany().HasForeignKey(r => r.AppliedSalaryCoefficientId).OnDelete(DeleteBehavior.Restrict);
        });
        mb.Entity<SalaryCoefficient>().HasIndex(s => new { s.EmployeeId, s.EffectiveFrom }).IsUnique();
		mb.Entity<User>().ToTable("Users");
		mb.Entity<Employee>().ToTable("Employees");
		mb.Entity<EmployeeStore>().ToTable("EmployeeStores");
		mb.Entity<Shift>().ToTable("Shifts");
		mb.Entity<ShiftRegistration>().ToTable("ShiftRegistrations");
		mb.Entity<Attendance>().ToTable("Attendances");
		mb.Entity<SalaryCoefficient>().ToTable("SalaryCoefficients");
		mb.Entity<Payroll>().ToTable("Payrolls");
		mb.Entity<PayrollDetail>().ToTable("PayrollDetails");
		mb.Entity<Payment>().ToTable("Payments");
		mb.Entity<RefreshToken>().ToTable("RefreshTokens");
		mb.Entity<SalaryGrade>().ToTable("SalaryGrades");
		mb.Entity<Holiday>().ToTable("Holidays");
		mb.Entity<InsuranceRate>().ToTable("InsuranceRates");
		mb.Entity(delegate(EntityTypeBuilder<DeliveryAllowance> e)
		{
			e.ToTable("DeliveryAllowances");
			e.HasIndex((DeliveryAllowance x) => new { x.EmployeeId, x.Year, x.Month }).IsUnique();
			e.HasOne((DeliveryAllowance x) => x.Employee).WithMany().HasForeignKey((DeliveryAllowance x) => x.EmployeeId);
			e.HasOne((DeliveryAllowance x) => x.Store).WithMany().HasForeignKey((DeliveryAllowance x) => x.StoreId);
			e.HasOne((DeliveryAllowance x) => x.UpdatedByUser).WithMany().HasForeignKey((DeliveryAllowance x) => x.UpdatedBy)
				.IsRequired(required: false);
		});
		mb.Entity(delegate(EntityTypeBuilder<EmployeeInsurance> e)
		{
			e.ToTable("EmployeeInsurances");
			e.HasKey((EmployeeInsurance x) => x.EmployeeId);
			e.HasOne((EmployeeInsurance x) => x.Employee).WithOne().HasForeignKey((EmployeeInsurance x) => x.EmployeeId);
			e.HasOne((EmployeeInsurance x) => x.InsuranceRate).WithMany().HasForeignKey((EmployeeInsurance x) => x.InsuranceRateId)
				.IsRequired(required: false);
			e.HasOne((EmployeeInsurance x) => x.UpdatedByUser).WithMany().HasForeignKey((EmployeeInsurance x) => x.UpdatedBy)
				.IsRequired(required: false);
		});
		mb.Entity(delegate(EntityTypeBuilder<EmployeeInsuranceExpense> e)
		{
			e.ToTable("EmployeeInsuranceExpenses");
			e.HasIndex((EmployeeInsuranceExpense x) => new { x.EmployeeId, x.Year, x.Month }).IsUnique();
			e.HasOne((EmployeeInsuranceExpense x) => x.Employee).WithMany().HasForeignKey((EmployeeInsuranceExpense x) => x.EmployeeId);
			e.HasOne((EmployeeInsuranceExpense x) => x.CreatedByUser).WithMany().HasForeignKey((EmployeeInsuranceExpense x) => x.CreatedBy)
				.IsRequired(required: false);
		});
		mb.Entity(delegate(EntityTypeBuilder<EmployeeWorkExperience> e)
		{
			e.ToTable("EmployeeWorkExperiences");
			e.HasOne((EmployeeWorkExperience x) => x.Employee).WithMany().HasForeignKey((EmployeeWorkExperience x) => x.EmployeeId)
				.OnDelete(DeleteBehavior.Cascade);
		});
		mb.Entity<ShiftTemplate>().ToTable("ShiftTemplates");
		mb.Entity(delegate(EntityTypeBuilder<Announcement> e)
		{
			e.ToTable("Announcements");
			e.HasOne((Announcement x) => x.Creator).WithMany().HasForeignKey((Announcement x) => x.CreatedBy)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.SetNull);
		});
		mb.Entity(delegate(EntityTypeBuilder<AnnouncementStore> e)
		{
			e.ToTable("AnnouncementStores");
			e.HasKey((AnnouncementStore x) => new { x.AnnouncementId, x.StoreId });
			e.HasOne((AnnouncementStore x) => x.Announcement).WithMany((Announcement x) => x.AnnouncementStores).HasForeignKey((AnnouncementStore x) => x.AnnouncementId)
				.OnDelete(DeleteBehavior.Cascade);
			e.HasOne((AnnouncementStore x) => x.Store).WithMany().HasForeignKey((AnnouncementStore x) => x.StoreId)
				.OnDelete(DeleteBehavior.Restrict);
		});
		mb.Entity<SalaryRaiseRule>().ToTable("SalaryRaiseRules");
		mb.Entity(delegate(EntityTypeBuilder<FaceRecognitionLog> e)
		{
			e.ToTable("FaceRecognitionLogs");
			e.HasIndex((FaceRecognitionLog x) => new { x.EmployeeId, x.RecognizedAt });
			e.HasOne((FaceRecognitionLog x) => x.Employee).WithMany().HasForeignKey((FaceRecognitionLog x) => x.EmployeeId)
				.OnDelete(DeleteBehavior.Cascade);
			e.HasOne((FaceRecognitionLog x) => x.Store).WithMany().HasForeignKey((FaceRecognitionLog x) => x.StoreId)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.SetNull);
		});
		mb.Entity(delegate(EntityTypeBuilder<User> e)
		{
			e.HasIndex((User x) => x.Username).IsUnique();
			e.HasIndex((User x) => x.Email).IsUnique();
			e.Property((User x) => x.Role).HasMaxLength(20);
		});
		mb.Entity(delegate(EntityTypeBuilder<Employee> e)
		{
			e.HasIndex((Employee x) => x.EmployeeCode).IsUnique();
			e.HasOne((Employee x) => x.User).WithOne((User x) => x.Employee).HasForeignKey((Employee x) => x.UserId);
			e.HasOne((Employee x) => x.PrimaryStore).WithMany().HasForeignKey((Employee x) => x.PrimaryStoreId)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.SetNull);
		});
		mb.Entity(delegate(EntityTypeBuilder<Store> e)
		{
			e.ToTable("Stores");
			e.HasOne((Store x) => x.Manager).WithMany().HasForeignKey((Store x) => x.ManagerEmployeeId)
				.IsRequired(required: false);
			e.HasIndex((Store x) => x.ManagerEmployeeId);
		});
		mb.Entity(delegate(EntityTypeBuilder<StoreManager> e)
		{
			e.ToTable("StoreManagers");
			e.HasKey((StoreManager x) => new { x.StoreId, x.EmployeeId });
			e.HasIndex((StoreManager x) => x.EmployeeId);
			e.HasOne((StoreManager x) => x.Store).WithMany((Store x) => x.StoreManagers).HasForeignKey((StoreManager x) => x.StoreId)
				.OnDelete(DeleteBehavior.Cascade);
			e.HasOne((StoreManager x) => x.Employee).WithMany().HasForeignKey((StoreManager x) => x.EmployeeId)
				.OnDelete(DeleteBehavior.Cascade);
		});
		mb.Entity(delegate(EntityTypeBuilder<EmployeeStore> e)
		{
			e.HasIndex((EmployeeStore x) => new { x.EmployeeId, x.StoreId }).IsUnique();
			e.HasOne((EmployeeStore x) => x.Employee).WithMany((Employee x) => x.EmployeeStores).HasForeignKey((EmployeeStore x) => x.EmployeeId);
			e.HasOne((EmployeeStore x) => x.Store).WithMany((Store x) => x.EmployeeStores).HasForeignKey((EmployeeStore x) => x.StoreId);
		});
		mb.Entity(delegate(EntityTypeBuilder<ShiftRegistration> e)
		{
			e.HasIndex((ShiftRegistration x) => new { x.EmployeeId, x.StoreId, x.WorkDate, x.StartTime, x.EndTime }).IsUnique();
			e.HasOne((ShiftRegistration x) => x.Employee).WithMany((Employee x) => x.ShiftRegistrations).HasForeignKey((ShiftRegistration x) => x.EmployeeId);
			e.HasOne((ShiftRegistration x) => x.Shift).WithMany((Shift x) => x.ShiftRegistrations).HasForeignKey((ShiftRegistration x) => x.ShiftId)
				.IsRequired(required: false);
			e.HasOne((ShiftRegistration x) => x.Store).WithMany().HasForeignKey((ShiftRegistration x) => x.StoreId);
			e.HasOne((ShiftRegistration x) => x.Reviewer).WithMany().HasForeignKey((ShiftRegistration x) => x.ReviewedBy)
				.IsRequired(required: false);
		});
		mb.Entity(delegate(EntityTypeBuilder<Attendance> e)
		{
			e.HasIndex((Attendance x) => new { x.EmployeeId, x.ShiftRegistrationId }).IsUnique().HasFilter("[ShiftRegistrationId] IS NOT NULL")
				.HasDatabaseName("UQ_Attendances_Employee_ShiftReg");
			e.Ignore((Attendance x) => x.WorkedHours);
			e.HasOne((Attendance x) => x.Employee).WithMany((Employee x) => x.Attendances).HasForeignKey((Attendance x) => x.EmployeeId);
			e.HasOne((Attendance x) => x.Store).WithMany((Store x) => x.Attendances).HasForeignKey((Attendance x) => x.StoreId);
			e.HasOne((Attendance x) => x.CreatedByUser).WithMany().HasForeignKey((Attendance x) => x.CreatedBy)
				.OnDelete(DeleteBehavior.Restrict);
			e.HasOne((Attendance x) => x.UpdatedByUser).WithMany().HasForeignKey((Attendance x) => x.UpdatedBy)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.Restrict);
		});
		mb.Entity(delegate(EntityTypeBuilder<SalaryCoefficient> e)
		{
			e.HasOne((SalaryCoefficient x) => x.Employee).WithMany((Employee x) => x.SalaryCoefficients).HasForeignKey((SalaryCoefficient x) => x.EmployeeId);
			e.HasOne((SalaryCoefficient x) => x.CreatedByUser).WithMany().HasForeignKey((SalaryCoefficient x) => x.CreatedBy)
				.OnDelete(DeleteBehavior.Restrict);
		});
		mb.Entity(delegate(EntityTypeBuilder<Payroll> e)
		{
			e.HasIndex((Payroll x) => new { x.StoreId, x.Year, x.Month, x.CreatedAt });
			e.HasOne((Payroll x) => x.Store).WithMany((Store x) => x.Payrolls).HasForeignKey((Payroll x) => x.StoreId);
			e.HasOne((Payroll x) => x.CreatedByUser).WithMany().HasForeignKey((Payroll x) => x.CreatedBy)
				.OnDelete(DeleteBehavior.Restrict);
			e.HasOne((Payroll x) => x.ApprovedByUser).WithMany().HasForeignKey((Payroll x) => x.ApprovedBy)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.Restrict);
		});
		mb.Entity(delegate(EntityTypeBuilder<PayrollAuditLog> e)
		{
			e.ToTable("PayrollAuditLogs");
			e.HasIndex((PayrollAuditLog x) => new { x.PayrollId, x.CreatedAt });
			e.HasOne((PayrollAuditLog x) => x.Payroll).WithMany().HasForeignKey((PayrollAuditLog x) => x.PayrollId)
				.OnDelete(DeleteBehavior.Cascade);
			e.HasOne((PayrollAuditLog x) => x.ChangedByUser).WithMany().HasForeignKey((PayrollAuditLog x) => x.ChangedBy)
				.OnDelete(DeleteBehavior.Restrict);
		});
		mb.Entity(delegate(EntityTypeBuilder<PayrollDetail> e)
		{
			e.HasIndex((PayrollDetail x) => new { x.PayrollId, x.EmployeeId }).IsUnique();
			e.Ignore((PayrollDetail x) => x.NetSalary);
			e.HasOne((PayrollDetail x) => x.Payroll).WithMany((Payroll x) => x.Details).HasForeignKey((PayrollDetail x) => x.PayrollId);
			e.HasOne((PayrollDetail x) => x.Employee).WithMany((Employee x) => x.PayrollDetails).HasForeignKey((PayrollDetail x) => x.EmployeeId)
				.OnDelete(DeleteBehavior.Restrict);
		});
		mb.Entity(delegate(EntityTypeBuilder<PayrollDetailAllowance> e)
		{
			e.ToTable("PayrollDetailAllowances");
			e.HasOne((PayrollDetailAllowance x) => x.PayrollDetail).WithMany((PayrollDetail x) => x.Allowances).HasForeignKey((PayrollDetailAllowance x) => x.PayrollDetailId)
				.OnDelete(DeleteBehavior.Cascade);
		});
		mb.Entity(delegate(EntityTypeBuilder<Payment> e)
		{
			e.HasOne((Payment x) => x.Payroll).WithMany((Payroll x) => x.Payments).HasForeignKey((Payment x) => x.PayrollId);
			e.HasOne((Payment x) => x.Employee).WithMany().HasForeignKey((Payment x) => x.EmployeeId)
				.OnDelete(DeleteBehavior.Restrict);
			e.HasOne((Payment x) => x.RecordedByUser).WithMany().HasForeignKey((Payment x) => x.RecordedBy)
				.OnDelete(DeleteBehavior.Restrict);
		});
		mb.Entity(delegate(EntityTypeBuilder<RefreshToken> e)
		{
			e.HasIndex((RefreshToken x) => x.Token).IsUnique();
			e.HasOne((RefreshToken x) => x.User).WithMany((User x) => x.RefreshTokens).HasForeignKey((RefreshToken x) => x.UserId);
		});
		mb.Entity(delegate(EntityTypeBuilder<SalaryGrade> e)
		{
			e.HasIndex((SalaryGrade x) => x.Code).IsUnique();
			e.Property((SalaryGrade x) => x.Code).HasMaxLength(20);
			e.Property((SalaryGrade x) => x.Type).HasMaxLength(10);
		});
		mb.Entity(delegate(EntityTypeBuilder<Holiday> e)
		{
			e.HasIndex((Holiday x) => x.Date).IsUnique();
		});
		mb.Entity<CareerPageSection>().ToTable("CareerPageSections");
		mb.Entity(delegate(EntityTypeBuilder<CareerPageSection> e)
		{
			e.HasIndex((CareerPageSection x) => x.SectionKey).IsUnique();
		});
		mb.Entity<JobPosting>().ToTable("JobPostings");
		mb.Entity(delegate(EntityTypeBuilder<JobPosting> e)
		{
			e.HasIndex((JobPosting x) => x.Slug).IsUnique();
			e.HasOne((JobPosting x) => x.Store).WithMany().HasForeignKey((JobPosting x) => x.StoreId)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.SetNull);
		});
		mb.Entity<JobApplication>().ToTable("JobApplications");
		mb.Entity(delegate(EntityTypeBuilder<JobApplication> e)
		{
			e.HasOne((JobApplication x) => x.JobPosting).WithMany((JobPosting x) => x.Applications).HasForeignKey((JobApplication x) => x.JobPostingId);
			e.HasOne((JobApplication x) => x.PreferredStore).WithMany().HasForeignKey((JobApplication x) => x.PreferredStoreId)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.SetNull);
			e.HasOne((JobApplication x) => x.AssignedStore).WithMany().HasForeignKey((JobApplication x) => x.AssignedStoreId)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.SetNull);
			e.HasOne((JobApplication x) => x.Employee).WithMany().HasForeignKey((JobApplication x) => x.EmployeeId)
				.IsRequired(required: false)
				.OnDelete(DeleteBehavior.SetNull);
			e.HasIndex((JobApplication x) => x.AssignedStoreId);
		});
		mb.Entity<CareerBlogPost>().ToTable("CareerBlogPosts");
		mb.Entity(delegate(EntityTypeBuilder<CareerBlogPost> e)
		{
			e.HasIndex((CareerBlogPost x) => x.Slug).IsUnique();
		});
	}
}
