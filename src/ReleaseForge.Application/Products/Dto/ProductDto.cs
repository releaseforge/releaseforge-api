using ReleaseForge.Application.Common.Dto;

namespace ReleaseForge.Application.Products.Dto;

public sealed record ProductDto(
    Guid Id,
    string Name,
    string Slug,
    string? Description,
    Guid? DevOpsOwnerId,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<TeamMemberDto> Members);
