using ReleaseForge.Application.Common.Dto;

namespace ReleaseForge.Application.Services.Dto;

public sealed record ServiceDto(
    Guid Id,
    Guid ProductId,
    string Name,
    string Slug,
    string Kind,
    string? Description,
    string? RepositoryUrl,
    string? DefaultBranch,
    string? Path,
    Guid? DevOpsOwnerId,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    IReadOnlyList<TeamMemberDto> Members);
