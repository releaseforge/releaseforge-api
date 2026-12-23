using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class ReleaseItemConfiguration : IEntityTypeConfiguration<ReleaseItem>
{
    public void Configure(EntityTypeBuilder<ReleaseItem> builder)
    {
        builder.ToTable("release_items");

        builder.HasKey(i => new { i.ReleaseId, i.ServiceId });

        builder.Property(i => i.ServiceVersion)
            .HasMaxLength(50)
            .IsRequired();

        builder.HasOne<Service>()
            .WithMany()
            .HasForeignKey(i => i.ServiceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
