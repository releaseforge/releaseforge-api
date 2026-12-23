using MediatR;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.DeleteTrackerAttachment;

/// <summary>Soft deletes an attachment. The metadata row and its bytes stay for audit.</summary>
public sealed record DeleteTrackerAttachmentCommand(
    Guid AttachmentId,
    Guid DeletedBy) : IRequest<Unit>;
