namespace ReleaseForge.Application.Environments.Dto;

public sealed record EnvironmentDto(Guid Id, Guid ProductId, string Name, string Slug, int SortOrder);
