namespace ReleaseForge.Application.Releases.Dto;

public sealed record ReleaseDto(
    Guid Id,
    Guid ProductId,
    string Version,
    string Title,
    string? Description,
    string Status,
    DateTime CreatedAt,
    DateTime? ReleasedAt,
    IReadOnlyList<ReleaseItemDto> Items);
