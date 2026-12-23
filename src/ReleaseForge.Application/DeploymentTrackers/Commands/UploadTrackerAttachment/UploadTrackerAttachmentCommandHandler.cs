using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.UploadTrackerAttachment;

internal sealed class UploadTrackerAttachmentCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IAttachmentStorage attachmentStorage,
    IUnitOfWork unitOfWork) : IRequestHandler<UploadTrackerAttachmentCommand, DeploymentTrackerAttachmentDto>
{
    public async Task<DeploymentTrackerAttachmentDto> Handle(
        UploadTrackerAttachmentCommand request,
        CancellationToken cancellationToken)
    {
        if (request.UpdateId is { } updateId)
        {
            _ = await trackerRepository.GetUpdateAsync(updateId, cancellationToken)
                ?? throw new NotFoundException("Deployment tracker update", updateId);
        }

        var attachment = attachmentStorage.Add(
            new AttachmentUpload(
                request.UpdateId,
                request.FileName,
                request.ContentType,
                request.Content,
                request.Description,
                request.UploadedBy));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DeploymentTrackerDtoFactory.Attachment(attachment);
    }
}
