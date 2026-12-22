using Microsoft.EntityFrameworkCore;

namespace WorkforceManagement.Api.Data;

internal static class TrainingModel
{
    internal static void Configure(ModelBuilder mb, bool sqlServer)
    {
        mb.Entity<TrainingCourse>(e =>
        {
            e.ToTable("TrainingCourses");
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingCourseRevision>(e =>
        {
            e.ToTable("TrainingCourseRevisions", t =>
            {
                t.HasCheckConstraint("CK_TrainingRevision_State", "\"State\" IN ('Draft','Published','Archived')");
                t.HasCheckConstraint("CK_TrainingRevision_PassPercent", "\"PassPercent\" BETWEEN 1 AND 100");
                t.HasCheckConstraint("CK_TrainingRevision_MaxAttempts", "\"MaxAttempts\" IS NULL OR \"MaxAttempts\" > 0");
                t.HasCheckConstraint("CK_TrainingRevision_Feedback", "\"FeedbackPolicy\" IN ('ScoreOnly','ExplanationAfterSubmit')");
            });
            e.Property(x => x.State).HasMaxLength(20);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.YouTubeVideoId).HasMaxLength(32);
            e.Property(x => x.FeedbackPolicy).HasMaxLength(32);
            e.Property(x => x.ConcurrencyStamp).HasMaxLength(64).IsConcurrencyToken();
            e.Property(x => x.PublishRequestKey).HasMaxLength(64);
            e.Property(x => x.PublishRequestHash).HasMaxLength(64);
            e.HasIndex(x => new { x.CourseId, x.RevisionNumber }).IsUnique();
            e.HasIndex(x => x.CourseId).IsUnique().HasFilter("\"State\" = 'Draft'");
            e.HasIndex(x => new { x.CourseId, x.PublishRequestKey }).IsUnique().HasFilter("\"PublishRequestKey\" IS NOT NULL");
            e.HasOne<TrainingCourse>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.PublishedByUserId).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingQuestion>(e =>
        {
            e.ToTable("TrainingQuestions");
            e.HasAlternateKey(x => new { x.Id, x.RevisionId });
            e.HasIndex(x => new { x.RevisionId, x.SortOrder }).IsUnique();
            e.HasOne(x => x.Revision).WithMany(x => x.Questions).HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingOption>(e =>
        {
            e.ToTable("TrainingOptions");
            e.HasAlternateKey(x => new { x.Id, x.QuestionId, x.RevisionId });
            e.HasIndex(x => new { x.QuestionId, x.SortOrder }).IsUnique();
            e.HasIndex(x => x.QuestionId).IsUnique().HasFilter(sqlServer ? "\"IsCorrect\" = 1" : "\"IsCorrect\" = TRUE");
            e.HasOne(x => x.Question).WithMany(x => x.Options).HasForeignKey(x => new { x.QuestionId, x.RevisionId })
                .HasPrincipalKey(x => new { x.Id, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingDeliveryBatch>(e =>
        {
            e.ToTable("TrainingDeliveryBatches", t =>
            {
                t.HasCheckConstraint("CK_TrainingDelivery_Mode", "\"AudienceMode\" IN ('AllActiveEmployees','Stores','Employees')");
                t.HasCheckConstraint("CK_TrainingDelivery_Late", "\"LatePolicy\" = 'AllowLate' OR (\"LatePolicy\" = 'BlockAfterDueDate' AND \"DueAtUtc\" IS NOT NULL)");
            });
            e.HasAlternateKey(x => new { x.Id, x.RevisionId });
            e.Property(x => x.RequestKey).HasMaxLength(64);
            e.Property(x => x.RequestHash).HasMaxLength(64);
            e.Property(x => x.Fingerprint).HasMaxLength(64);
            e.Property(x => x.AudienceMode).HasMaxLength(24);
            e.Property(x => x.LatePolicy).HasMaxLength(24);
            e.HasIndex(x => new { x.RevisionId, x.RequestKey }).IsUnique();
            e.HasOne<TrainingCourseRevision>().WithMany().HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingCourseAssignment>(e =>
        {
            e.ToTable("TrainingCourseAssignments", t =>
            {
                t.HasCheckConstraint("CK_TrainingAssignment_Draft", "\"DraftEpoch\" > 0 AND \"DraftVersion\" >= 0");
                t.HasCheckConstraint("CK_TrainingAssignment_Position", "\"LastVideoPositionSeconds\" >= 0 AND (\"VideoDurationSeconds\" IS NULL OR \"VideoDurationSeconds\" >= 0)");
                t.HasCheckConstraint("CK_TrainingAssignment_Late", "\"LatePolicy\" = 'AllowLate' OR (\"LatePolicy\" = 'BlockAfterDueDate' AND \"EffectiveDueAtUtc\" IS NOT NULL)");
            });
            e.HasAlternateKey(x => new { x.Id, x.RevisionId });
            e.Property(x => x.LatePolicy).HasMaxLength(24);
            e.Property(x => x.PlaybackSessionId).HasMaxLength(64);
            e.Property(x => x.DraftEpoch).HasDefaultValue(1);
            e.HasIndex(x => new { x.RevisionId, x.EmployeeId }).IsUnique();
            e.HasIndex(x => new { x.EmployeeId, x.CompletedAt, x.AssignedAt });
            e.HasOne(x => x.Revision).WithMany().HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<TrainingDeliveryBatch>().WithMany().HasForeignKey(x => new { x.FirstDeliveryBatchId, x.RevisionId })
                .HasPrincipalKey(x => new { x.Id, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingAssignmentStore>(e =>
        {
            e.ToTable("TrainingAssignmentStores");
            e.HasKey(x => new { x.AssignmentId, x.StoreId });
            e.HasIndex(x => new { x.StoreId, x.AssignmentId });
            e.HasOne(x => x.Assignment).WithMany(x => x.Stores).HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Store>().WithMany().HasForeignKey(x => x.StoreId).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingQuizDraftAnswer>(e =>
        {
            e.ToTable("TrainingQuizDraftAnswers");
            e.HasKey(x => new { x.AssignmentId, x.QuestionId });
            e.HasOne<TrainingCourseAssignment>().WithMany().HasForeignKey(x => new { x.AssignmentId, x.RevisionId })
                .HasPrincipalKey(x => new { x.Id, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<TrainingOption>().WithMany().HasForeignKey(x => new { x.SelectedOptionId, x.QuestionId, x.RevisionId })
                .HasPrincipalKey(x => new { x.Id, x.QuestionId, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingQuizAttempt>(e =>
        {
            e.ToTable("TrainingQuizAttempts", t =>
            {
                t.HasCheckConstraint("CK_TrainingAttempt_Counts", "\"QuestionCount\" > 0 AND \"CorrectCount\" >= 0 AND \"CorrectCount\" <= \"QuestionCount\" AND \"PassPercent\" BETWEEN 1 AND 100 AND \"SubmittedDraftEpoch\" > 0");
            });
            e.HasAlternateKey(x => new { x.Id, x.RevisionId });
            e.Property(x => x.RequestKey).HasMaxLength(64);
            e.Property(x => x.RequestHash).HasMaxLength(64);
            e.HasIndex(x => new { x.AssignmentId, x.RequestKey }).IsUnique();
            e.HasIndex(x => new { x.AssignmentId, x.SubmittedDraftEpoch }).IsUnique();
            e.HasOne<TrainingCourseAssignment>().WithMany().HasForeignKey(x => new { x.AssignmentId, x.RevisionId })
                .HasPrincipalKey(x => new { x.Id, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingQuizAttemptAnswer>(e =>
        {
            e.ToTable("TrainingQuizAttemptAnswers");
            e.HasKey(x => new { x.AttemptId, x.QuestionId });
            e.HasOne(x => x.Attempt).WithMany(x => x.Answers).HasForeignKey(x => new { x.AttemptId, x.RevisionId })
                .HasPrincipalKey(x => new { x.Id, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<TrainingOption>().WithMany().HasForeignKey(x => new { x.SelectedOptionId, x.QuestionId, x.RevisionId })
                .HasPrincipalKey(x => new { x.Id, x.QuestionId, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingAssignmentAdjustment>(e =>
        {
            e.ToTable("TrainingAssignmentAdjustments", t => t.HasCheckConstraint("CK_TrainingAdjustment_Kind",
                "(\"Kind\" = 'GrantAttempts' AND \"ExtraAttempts\" IS NOT NULL AND \"ExtraAttempts\" > 0 AND \"OldDueAtUtc\" IS NULL AND \"NewDueAtUtc\" IS NULL) OR (\"Kind\" = 'ExtendDeadline' AND \"ExtraAttempts\" IS NULL AND \"OldDueAtUtc\" IS NOT NULL AND \"NewDueAtUtc\" IS NOT NULL AND \"NewDueAtUtc\" > \"OldDueAtUtc\")"));
            e.Property(x => x.Kind).HasMaxLength(24);
            e.Property(x => x.RequestKey).HasMaxLength(64);
            e.Property(x => x.RequestHash).HasMaxLength(64);
            e.HasIndex(x => new { x.AssignmentId, x.RequestKey }).IsUnique();
            e.HasOne<TrainingCourseAssignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
