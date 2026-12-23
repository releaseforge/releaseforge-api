namespace ReleaseForge.Application.Pipelines.Dto;

public sealed record PipelineDto(Guid Id, Guid ServiceId, string Name, DateTime CreatedAt);
