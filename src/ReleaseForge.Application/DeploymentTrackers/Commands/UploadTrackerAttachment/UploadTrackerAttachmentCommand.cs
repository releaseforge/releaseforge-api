using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.UploadTrackerAttachment;

/// <summary>
/// Stores one file and returns its id. The editor calls this for inline images, which are
/// referenced from DetailsHtml and claimed when the update is saved.
/// </summary>
public sealed record UploadTrackerAttachmentCommand(
    Guid? UpdateId,
    Guid UploadedBy,
    string FileName,
    string ContentType,
    byte[] Content,
    string? Description) : IRequest<DeploymentTrackerAttachmentDto>;
