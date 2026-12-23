using MediatR;
using ReleaseForge.Application.Common.Dto;
using ReleaseForge.Application.Products.Dto;

namespace ReleaseForge.Application.Products.Commands.UpdateProduct;

public sealed record UpdateProductCommand(
    Guid Id,
    string Name,
    string? Description,
    Guid? DevOpsOwnerId,
    List<TeamMemberInput>? Members = null) : IRequest<ProductDto>;
