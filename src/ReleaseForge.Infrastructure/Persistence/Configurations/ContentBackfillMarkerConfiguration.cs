using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class ContentBackfillMarkerConfiguration : IEntityTypeConfiguration<ContentBackfillMarker>
{
    public void Configure(EntityTypeBuilder<ContentBackfillMarker> builder)
    {
        builder.ToTable("content_backfill_markers");

        builder.HasKey(marker => marker.Name);
        builder.Property(marker => marker.Name)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(marker => marker.CompletedAtUtc)
            .IsRequired();
    }
}
