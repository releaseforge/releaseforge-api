namespace ReleaseForge.Application.DeploymentTrackers.Dto;

public sealed record DeploymentTrackerRecipientDto(
    Guid Id,
    string Email,
    string Type);

public sealed record DeploymentTrackerDto(
    Guid Id,
    string Name,
    string? Description,
    string Environment,
    DateTime ScheduledAtUtc,
    DateTime? StartedAtUtc,
    DateTime? EndedAtUtc,
    string Status,
    string? ThreadRootMessageId,
    Guid CreatedBy,
    DateTime CreatedAt,
    int UpdateCount,
    List<DeploymentTrackerRecipientDto> Recipients,
    uint RowVersion);
