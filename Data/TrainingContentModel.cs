using Microsoft.EntityFrameworkCore;

namespace WorkforceManagement.Api.Data;

internal static class TrainingContentModel
{
    internal static void Configure(ModelBuilder mb)
    {
        mb.Entity<TrainingCourseRevision>(e =>
        {
            e.Property(x => x.ContentFormat).HasMaxLength(20).HasDefaultValue("LegacyV3");
            e.Property(x => x.CompletionMode).HasMaxLength(24).HasDefaultValue("Quiz");
            e.ToTable("TrainingCourseRevisions", t =>
            {
                t.HasCheckConstraint("CK_TrainingRevision_Format", "\"ContentFormat\" IN ('LegacyV3','BlocksV4') AND (\"ContentFormat\" <> 'LegacyV3' OR (\"YouTubeVideoId\" IS NOT NULL AND \"CompletionMode\"='Quiz'))");
                t.HasCheckConstraint("CK_TrainingRevision_Mode", "(\"CompletionMode\"='Quiz' AND \"PassPercent\" IS NOT NULL AND \"PassPercent\" BETWEEN 1 AND 100 AND \"FeedbackPolicy\" IS NOT NULL AND \"FeedbackPolicy\" IN ('ScoreOnly','ExplanationAfterSubmit')) OR (\"CompletionMode\"='Acknowledgement' AND \"PassPercent\" IS NULL AND \"FeedbackPolicy\" IS NULL AND \"MaxAttempts\" IS NULL)");
            });
            e.HasMany(x => x.Blocks).WithOne().HasForeignKey(x => x.RevisionId).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingCourseAssignment>(e =>
        {
            e.Property(x => x.AcknowledgementRequestKey).HasMaxLength(64);
            e.Property(x => x.AcknowledgementRequestHash).HasMaxLength(64);
            e.HasOne<User>().WithMany().HasForeignKey(x => x.AcknowledgedByUserId).OnDelete(DeleteBehavior.NoAction);
            e.ToTable("TrainingCourseAssignments", t => t.HasCheckConstraint("CK_TrainingAssignment_Ack", "(\"AcknowledgedAt\" IS NULL AND \"AcknowledgedByUserId\" IS NULL AND \"AcknowledgementRequestKey\" IS NULL AND \"AcknowledgementRequestHash\" IS NULL AND \"AcknowledgementReceiptJson\" IS NULL) OR (\"AcknowledgedAt\" IS NOT NULL AND \"AcknowledgedByUserId\" IS NOT NULL AND \"AcknowledgementRequestKey\" IS NOT NULL AND \"AcknowledgementRequestHash\" IS NOT NULL AND \"AcknowledgementReceiptJson\" IS NOT NULL AND \"CompletedAt\" IS NOT NULL)"));
        });
        mb.Entity<TrainingContentBlock>(e =>
        {
            e.ToTable("TrainingContentBlocks", t => t.HasCheckConstraint("CK_TrainingBlock_Kind", "\"SortOrder\">0 AND ((\"Kind\" IN ('Heading','Paragraph') AND \"MediaAssetId\" IS NULL AND \"YouTubeVideoId\" IS NULL) OR (\"Kind\"='Image' AND \"Text\" IS NULL AND \"YouTubeVideoId\" IS NULL) OR (\"Kind\"='Video' AND \"Text\" IS NULL AND (\"MediaAssetId\" IS NULL OR \"YouTubeVideoId\" IS NULL)))"));
            e.HasAlternateKey(x => new { x.Id, x.RevisionId });
            e.HasIndex(x => new { x.RevisionId, x.SortOrder }).IsUnique();
            e.Property(x => x.Kind).HasMaxLength(20);
            e.Property(x => x.Text).HasMaxLength(10000);
            e.Property(x => x.AltText).HasMaxLength(500);
            e.Property(x => x.Caption).HasMaxLength(500);
            e.Property(x => x.YouTubeVideoId).HasMaxLength(32);
            e.HasOne<TrainingMediaAsset>().WithMany().HasForeignKey(x => x.MediaAssetId).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingMediaAsset>(e =>
        {
            e.ToTable("TrainingMediaAssets", t => t.HasCheckConstraint("CK_TrainingMedia_Size", "\"ByteLength\">0"));
            e.Property(x => x.StorageKey).HasMaxLength(64);
            e.Property(x => x.ContentType).HasMaxLength(32);
            e.HasIndex(x => x.StorageKey).IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UploadedByUserId).OnDelete(DeleteBehavior.NoAction);
        });
        mb.Entity<TrainingVideoProgress>(e =>
        {
            e.ToTable("TrainingVideoProgress", t => t.HasCheckConstraint("CK_TrainingVideo_Position", "\"LastPositionSeconds\">=0 AND \"LastSequence\">=0 AND (\"DurationSeconds\" IS NULL OR (\"DurationSeconds\">0 AND \"LastPositionSeconds\"<=\"DurationSeconds\"))"));
            e.HasKey(x => new { x.AssignmentId, x.BlockId });
            e.Property(x => x.PlaybackSessionId).HasMaxLength(64);
            e.HasOne<TrainingCourseAssignment>().WithMany().HasForeignKey(x => new { x.AssignmentId, x.RevisionId }).HasPrincipalKey(x => new { x.Id, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<TrainingContentBlock>().WithMany().HasForeignKey(x => new { x.BlockId, x.RevisionId }).HasPrincipalKey(x => new { x.Id, x.RevisionId }).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
