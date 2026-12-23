using MediatR;
using ReleaseForge.Application.Common.Dto;
using ReleaseForge.Application.Products.Dto;

namespace ReleaseForge.Application.Products.Commands.CreateProduct;

public sealed record CreateProductCommand(
    string Name,
    string? Description,
    Guid? DevOpsOwnerId,
    List<TeamMemberInput>? Members = null,
    bool SetupDefaults = true) : IRequest<ProductDto>;
