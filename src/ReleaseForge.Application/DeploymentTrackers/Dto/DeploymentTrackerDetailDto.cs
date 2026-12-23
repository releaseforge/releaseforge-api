namespace ReleaseForge.Application.DeploymentTrackers.Dto;

public sealed record DeploymentTrackerAttachmentDto(
    Guid Id,
    Guid? UpdateId,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    string? Description,
    Guid UploadedBy,
    DateTime UploadedAt,
    bool IsImage,
    string ContentUrl);

public sealed record DeploymentTrackerUpdateDto(
    Guid Id,
    int Seq,
    DateTime TimeUtc,
    string UpdatedBy,
    Guid UpdatedById,
    string UpdatedByRole,
    string? Component,
    string Status,
    string Summary,
    string? DetailsHtml,
    string? Notes,
    int Version,
    DateTime CreatedAt,
    List<DeploymentTrackerAttachmentDto> Attachments,
    uint RowVersion);

public sealed record DeploymentTrackerDetailDto(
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
    List<DeploymentTrackerRecipientDto> Recipients,
    List<DeploymentTrackerUpdateDto> Updates,
    uint RowVersion);
