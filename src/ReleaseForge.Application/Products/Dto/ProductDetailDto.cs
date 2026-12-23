using ReleaseForge.Application.Common.Dto;

namespace ReleaseForge.Application.Products.Dto;

public sealed record ProductDetailDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    Guid? DevOpsOwnerId,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int ServiceCount,
    int ReleaseCount,
    int EnvironmentCount,
    IReadOnlyList<TeamMemberDto> Members);
