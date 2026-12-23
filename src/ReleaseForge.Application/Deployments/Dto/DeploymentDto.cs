namespace ReleaseForge.Application.Deployments.Dto;

public sealed record DeploymentDto(
    Guid Id,
    Guid ServiceId,
    Guid? ReleaseId,
    Guid EnvironmentId,
    string Version,
    string Status,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt);
