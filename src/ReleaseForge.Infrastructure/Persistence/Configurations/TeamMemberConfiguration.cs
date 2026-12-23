using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Configurations;

internal sealed class ProductMemberConfiguration : IEntityTypeConfiguration<ProductMember>
{
    public void Configure(EntityTypeBuilder<ProductMember> builder)
    {
        builder.ToTable("product_members");
        builder.HasKey(m => new { m.ProductId, m.UserId });
        builder.Property(m => m.Role).HasMaxLength(50).IsRequired();
        builder.HasIndex(m => m.UserId);
    }
}

internal sealed class ServiceMemberConfiguration : IEntityTypeConfiguration<ServiceMember>
{
    public void Configure(EntityTypeBuilder<ServiceMember> builder)
    {
        builder.ToTable("service_members");
        builder.HasKey(m => new { m.ServiceId, m.UserId });
        builder.Property(m => m.Role).HasMaxLength(50).IsRequired();
        builder.HasIndex(m => m.UserId);
    }
}
