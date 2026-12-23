using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class DeploymentTrackerConfiguration : IEntityTypeConfiguration<DeploymentTracker>
{
    public void Configure(EntityTypeBuilder<DeploymentTracker> builder)
    {
        builder.ToTable("deployment_trackers");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        // Maps the PostgreSQL xmin system column; no schema column is added.
        builder.Property(t => t.RowVersion).IsRowVersion();

        builder.Property(t => t.Name)
            .HasMaxLength(DeploymentTracker.NameMaxLength)
            .IsRequired();

        builder.Property(t => t.Description)
            .HasColumnType("text");

        builder.Property(t => t.Environment)
            .HasMaxLength(DeploymentTracker.EnvironmentMaxLength)
            .IsRequired();

        builder.Property(t => t.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(t => t.ThreadRootMessageId)
            .HasMaxLength(DeploymentTracker.ThreadMessageIdMaxLength);

        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => t.ScheduledAtUtc);
        builder.HasIndex(t => t.CreatedAt);

        builder.HasMany(t => t.Recipients)
            .WithOne()
            .HasForeignKey(r => r.DeploymentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(t => t.Recipients)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(t => t.Updates)
            .WithOne()
            .HasForeignKey(u => u.DeploymentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(t => t.Updates)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class DeploymentTrackerRecipientConfiguration : IEntityTypeConfiguration<DeploymentTrackerRecipient>
{
    public void Configure(EntityTypeBuilder<DeploymentTrackerRecipient> builder)
    {
        builder.ToTable("deployment_tracker_recipients");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.Email)
            .HasMaxLength(DeploymentTrackerRecipient.EmailMaxLength)
            .IsRequired();

        builder.Property(r => r.Type)
            .HasConversion<string>()
            .HasMaxLength(10)
            .IsRequired();

        builder.HasIndex(r => new { r.DeploymentId, r.Email })
            .IsUnique();
    }
}

internal sealed class DeploymentTrackerUpdateConfiguration : IEntityTypeConfiguration<DeploymentTrackerUpdate>
{
    public void Configure(EntityTypeBuilder<DeploymentTrackerUpdate> builder)
    {
        builder.ToTable("deployment_tracker_updates");

        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        // Maps the PostgreSQL xmin system column; no schema column is added.
        builder.Property(u => u.RowVersion).IsRowVersion();

        builder.Property(u => u.Seq).IsRequired();

        builder.Property(u => u.UpdatedBy)
            .HasMaxLength(DeploymentTrackerUpdate.UpdatedByMaxLength)
            .IsRequired();

        // Author id, so editing can be limited to the person who posted the update.
        builder.Property(u => u.UpdatedByUserId).IsRequired();

        builder.HasIndex(u => u.UpdatedByUserId);

        builder.Property(u => u.UpdatedByRole)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(u => u.Component)
            .HasMaxLength(DeploymentTrackerUpdate.ComponentMaxLength);

        builder.Property(u => u.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(u => u.Summary)
            .HasMaxLength(DeploymentTrackerUpdate.SummaryMaxLength)
            .IsRequired();

        builder.Property(u => u.DetailsHtml)
            .HasColumnType("text");

        builder.Property(u => u.Notes)
            .HasColumnType("text");

        builder.Property(u => u.Version).IsRequired();
        builder.Property(u => u.CreatedAt).IsRequired();

        // The sequence is per deployment and must stay unique.
        builder.HasIndex(u => new { u.DeploymentId, u.Seq })
            .IsUnique();

        builder.HasMany(u => u.Versions)
            .WithOne()
            .HasForeignKey(v => v.UpdateId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(u => u.Versions)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(u => u.Attachments)
            .WithOne()
            .HasForeignKey(a => a.UpdateId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(u => u.Attachments)
            .UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class DeploymentTrackerUpdateVersionConfiguration
    : IEntityTypeConfiguration<DeploymentTrackerUpdateVersion>
{
    public void Configure(EntityTypeBuilder<DeploymentTrackerUpdateVersion> builder)
    {
        builder.ToTable("deployment_tracker_update_versions");

        builder.HasKey(v => new { v.UpdateId, v.Version });

        builder.Property(v => v.Version).IsRequired();

        builder.Property(v => v.SummaryOld)
            .HasMaxLength(DeploymentTrackerUpdate.SummaryMaxLength)
            .IsRequired();

        builder.Property(v => v.DetailsHtmlOld)
            .HasColumnType("text");

        builder.Property(v => v.NotesOld)
            .HasColumnType("text");

        builder.Property(v => v.EditedBy).IsRequired();
        builder.Property(v => v.EditedAt).IsRequired();
    }
}

internal sealed class DeploymentTrackerAttachmentConfiguration
    : IEntityTypeConfiguration<DeploymentTrackerAttachment>
{
    public void Configure(EntityTypeBuilder<DeploymentTrackerAttachment> builder)
    {
        builder.ToTable("deployment_tracker_attachments");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.FileName)
            .HasMaxLength(DeploymentTrackerAttachment.FileNameMaxLength)
            .IsRequired();

        builder.Property(a => a.ContentType)
            .HasMaxLength(DeploymentTrackerAttachment.ContentTypeMaxLength)
            .IsRequired();

        builder.Property(a => a.SizeBytes).IsRequired();

        builder.Property(a => a.Sha256)
            .HasMaxLength(DeploymentTrackerAttachment.Sha256MaxLength)
            .IsRequired();

        builder.Property(a => a.Description)
            .HasMaxLength(DeploymentTrackerAttachment.DescriptionMaxLength);

        builder.Property(a => a.UploadedBy).IsRequired();
        builder.Property(a => a.UploadedAt).IsRequired();

        builder.HasIndex(a => a.UpdateId);
        builder.HasIndex(a => a.IsDeleted);

        // Attachment bytes live in their own table, one row per attachment.
        builder.HasOne<DeploymentTrackerAttachmentContent>()
            .WithOne()
            .HasForeignKey<DeploymentTrackerAttachmentContent>(c => c.AttachmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class DeploymentTrackerAttachmentContentConfiguration
    : IEntityTypeConfiguration<DeploymentTrackerAttachmentContent>
{
    public void Configure(EntityTypeBuilder<DeploymentTrackerAttachmentContent> builder)
    {
        builder.ToTable("deployment_tracker_attachment_contents");

        builder.HasKey(c => c.AttachmentId);
        builder.Property(c => c.AttachmentId).ValueGeneratedNever();

        builder.Property(c => c.Content)
            .HasColumnType("bytea")
            .IsRequired();

        // No navigation points here on purpose: the bytes cannot be Included by
        // accident, and only the download query projects this column.
    }
}
