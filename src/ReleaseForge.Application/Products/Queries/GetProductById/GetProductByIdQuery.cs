using MediatR;
using ReleaseForge.Application.Products.Dto;

namespace ReleaseForge.Application.Products.Queries.GetProductById;

public sealed record GetProductByIdQuery(Guid Id) : IRequest<ProductDetailDto?>;
