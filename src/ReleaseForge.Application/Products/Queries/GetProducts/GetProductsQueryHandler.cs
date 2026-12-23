using MediatR;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Products.Dto;

namespace ReleaseForge.Application.Products.Queries.GetProducts;

internal sealed class GetProductsQueryHandler(
    IProductRepository productRepository) : IRequestHandler<GetProductsQuery, List<ProductDto>>
{
    public async Task<List<ProductDto>> Handle(GetProductsQuery request, CancellationToken cancellationToken)
    {
        var products = await productRepository.GetAllAsync(cancellationToken);

        return products.Select(ProductDtoFactory.From).ToList();
    }
}
