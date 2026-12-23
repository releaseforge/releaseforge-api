using MediatR;
using ReleaseForge.Application.Common.Dto;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Products.Dto;

namespace ReleaseForge.Application.Products.Queries.GetProductById;

internal sealed class GetProductByIdQueryHandler(
    IProductRepository productRepository) : IRequestHandler<GetProductByIdQuery, ProductDetailDto?>
{
    public async Task<ProductDetailDto?> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(request.Id, cancellationToken);

        if (product is null)
            return null;

        return new ProductDetailDto(
            product.Id,
            product.Name,
            product.Slug,
            product.Description,
            product.DevOpsOwnerId,
            product.CreatedAt,
            product.UpdatedAt,
            product.Services.Count,
            product.Releases.Count,
            product.Environments.Count,
            product.Members
                .Select(member => new TeamMemberDto(member.UserId, member.Role))
                .ToList());
    }
}
