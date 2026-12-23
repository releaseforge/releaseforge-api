using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerUpdate;

/// <summary>A file sent with the update. Inline editor images are uploaded separately.</summary>
public sealed record TrackerAttachmentInput(
    string FileName,
    string ContentType,
    byte[] Content,
    string? Description);

public sealed record AddTrackerUpdateCommand(
    Guid DeploymentTrackerId,
    Guid UpdatedById,
    string UpdatedBy,
    DeploymentUpdateAuthorRole UpdatedByRole,
    string? Component,
    DeploymentUpdateStatus Status,
    string Summary,
    string? DetailsHtml,
    string? Notes,
    IReadOnlyList<TrackerAttachmentInput> Attachments) : IRequest<DeploymentTrackerDetailDto>;
