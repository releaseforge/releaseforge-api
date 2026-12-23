using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class EmailOutboxMessageConfiguration : IEntityTypeConfiguration<EmailOutboxMessage>
{
    public void Configure(EntityTypeBuilder<EmailOutboxMessage> builder)
    {
        builder.ToTable("email_outbox");

        builder.HasKey(message => message.Id);
        builder.Property(message => message.Id).ValueGeneratedNever();

        // Null for server notifications (deployment request approval/decision, team assignment).
        builder.Property(message => message.DeploymentTrackerId);

        builder.Property(message => message.Kind)
            .HasConversion<string>()
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(message => message.OrderKey).IsRequired();

        builder.Property(message => message.ToEmails)
            .HasMaxLength(EmailOutboxMessage.EmailsMaxLength)
            .IsRequired();

        builder.Property(message => message.CcEmails)
            .HasMaxLength(EmailOutboxMessage.EmailsMaxLength)
            .IsRequired();

        builder.Property(message => message.Subject)
            .HasMaxLength(EmailOutboxMessage.SubjectMaxLength)
            .IsRequired();

        builder.Property(message => message.HtmlBody)
            .HasColumnType("text")
            .IsRequired();

        builder.Property(message => message.MessageId)
            .HasMaxLength(EmailOutboxMessage.MessageIdMaxLength)
            .IsRequired();

        builder.Property(message => message.InReplyTo)
            .HasMaxLength(EmailOutboxMessage.MessageIdMaxLength);

        builder.Property(message => message.References)
            .HasMaxLength(EmailOutboxMessage.MessageIdMaxLength);

        builder.Property(message => message.InlineImagesJson)
            .HasColumnType("text");

        builder.Property(message => message.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(message => message.Attempts).IsRequired();
        builder.Property(message => message.NextAttemptAtUtc).IsRequired();

        builder.Property(message => message.LastError)
            .HasMaxLength(EmailOutboxMessage.LastErrorMaxLength);

        builder.Property(message => message.CreatedAt).IsRequired();
        builder.Property(message => message.SentAt);

        // The worker polls by status and due time.
        builder.HasIndex(message => new { message.Status, message.NextAttemptAtUtc });

        // One reminder per deployment, enforced by the database so a restart or a second
        // instance cannot send it twice.
        builder.HasIndex(message => new { message.DeploymentTrackerId, message.Kind })
            .IsUnique()
            .HasFilter("\"Kind\" = 'Reminder'");

        // The head-of-queue lookup per tracker.
        builder.HasIndex(message => new { message.DeploymentTrackerId, message.Status, message.OrderKey });
    }
}
