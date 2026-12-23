using ReleaseForge.Application.Common.Dto;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Products.Dto;

internal static class ProductDtoFactory
{
    public static ProductDto From(Product product) => new(
        product.Id,
        product.Name,
        product.Slug,
        product.Description,
        product.DevOpsOwnerId,
        product.CreatedAt,
        product.UpdatedAt,
        product.Members
            .Select(member => new TeamMemberDto(member.UserId, member.Role))
            .ToList());
}
