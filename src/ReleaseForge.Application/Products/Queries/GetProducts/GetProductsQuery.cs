using MediatR;
using ReleaseForge.Application.Products.Dto;

namespace ReleaseForge.Application.Products.Queries.GetProducts;

public sealed record GetProductsQuery : IRequest<List<ProductDto>>;
