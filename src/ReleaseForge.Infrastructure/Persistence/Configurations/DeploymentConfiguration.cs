using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class DeploymentConfiguration : IEntityTypeConfiguration<Deployment>
{
    public void Configure(EntityTypeBuilder<Deployment> builder)
    {
        builder.ToTable("deployments");

        builder.HasKey(d => d.Id);

        builder.Property(d => d.Id)
            .ValueGeneratedNever();

        // Maps the PostgreSQL xmin system column; no schema column is added.
        builder.Property(d => d.RowVersion).IsRowVersion();

        builder.Property(d => d.Version)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(d => d.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(d => d.LogText)
            .HasColumnType("text");

        builder.HasIndex(d => d.ServiceId);
        builder.HasIndex(d => d.ReleaseId);

        // A deployment request can queue at most one deployment per service, even if two
        // approvals slip past the concurrency token. Ad-hoc deployments (null request id)
        // never conflict because PostgreSQL treats NULLs as distinct in unique indexes, so
        // no partial-index filter is needed.
        builder.HasIndex(d => new { d.DeploymentRequestId, d.ServiceId })
            .IsUnique();

        builder.HasOne<DeploymentRequest>()
            .WithMany()
            .HasForeignKey(d => d.DeploymentRequestId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<Service>()
            .WithMany()
            .HasForeignKey(d => d.ServiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Release>()
            .WithMany()
            .HasForeignKey(d => d.ReleaseId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<DeploymentEnvironment>()
            .WithMany()
            .HasForeignKey(d => d.EnvironmentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
