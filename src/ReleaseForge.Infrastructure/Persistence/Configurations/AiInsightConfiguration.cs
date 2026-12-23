using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class AiInsightConfiguration : IEntityTypeConfiguration<AiInsight>
{
    public void Configure(EntityTypeBuilder<AiInsight> builder)
    {
        builder.ToTable("ai_insights");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Id)
            .ValueGeneratedNever();

        builder.Property(i => i.EntityType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(i => i.Kind)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(i => i.PayloadJson)
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(i => i.Model)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(i => i.PromptVersion)
            .IsRequired();

        builder.Property(i => i.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(i => i.Error)
            .HasMaxLength(2000);

        builder.HasIndex(i => new { i.EntityType, i.EntityId, i.Kind, i.CreatedAt });
    }
}
