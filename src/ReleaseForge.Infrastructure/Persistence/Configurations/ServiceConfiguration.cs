using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.ToTable("services");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id)
            .ValueGeneratedNever();

        builder.Property(s => s.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.Slug)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.Kind)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(s => s.Description)
            .HasMaxLength(500);

        builder.Property(s => s.RepositoryUrl)
            .HasMaxLength(500);

        builder.Property(s => s.DefaultBranch)
            .HasMaxLength(100);

        builder.Property(s => s.Path)
            .HasMaxLength(200);

        builder.HasIndex(s => new { s.ProductId, s.Slug })
            .IsUnique();

        builder.HasMany(s => s.Pipelines)
            .WithOne()
            .HasForeignKey(p => p.ServiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(s => s.Members)
            .WithOne()
            .HasForeignKey(m => m.ServiceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
