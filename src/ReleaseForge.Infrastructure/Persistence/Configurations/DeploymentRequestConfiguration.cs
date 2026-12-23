using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class DeploymentRequestConfiguration : IEntityTypeConfiguration<DeploymentRequest>
{
    public void Configure(EntityTypeBuilder<DeploymentRequest> builder)
    {
        builder.ToTable("deployment_requests");

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        // Maps the PostgreSQL xmin system column; no schema column is added.
        builder.Property(r => r.RowVersion).IsRowVersion();

        builder.Property(r => r.Status).HasMaxLength(30).IsRequired();
        builder.Property(r => r.DeploymentType).HasMaxLength(40).IsRequired();
        builder.Property(r => r.NotesHtml).HasColumnType("text");
        builder.Property(r => r.DecisionNote).HasMaxLength(1000);

        builder.HasIndex(r => r.ProductId);
        builder.HasIndex(r => r.ReleaseId);

        builder.OwnsMany(r => r.Contributors, owned =>
        {
            owned.ToJson();
            owned.Property(c => c.Role).HasMaxLength(50);
        });
    }
}

internal sealed class EmailMessageConfiguration : IEntityTypeConfiguration<EmailMessage>
{
    public void Configure(EntityTypeBuilder<EmailMessage> builder)
    {
        builder.ToTable("emails");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Kind).HasMaxLength(40).IsRequired();
        builder.Property(e => e.Subject).HasMaxLength(300).IsRequired();
        builder.Property(e => e.Html).HasColumnType("text");
        builder.Property(e => e.Text).HasColumnType("text");

        builder.HasIndex(e => e.ProductId);
        builder.HasIndex(e => e.CreatedAt);
    }
}
