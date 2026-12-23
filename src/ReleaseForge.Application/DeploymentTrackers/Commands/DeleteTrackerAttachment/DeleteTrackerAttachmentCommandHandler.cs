using MediatR;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.DeleteTrackerAttachment;

internal sealed class DeleteTrackerAttachmentCommandHandler(
    IAttachmentStorage attachmentStorage,
    IUnitOfWork unitOfWork) : IRequestHandler<DeleteTrackerAttachmentCommand, Unit>
{
    public async Task<Unit> Handle(
        DeleteTrackerAttachmentCommand request,
        CancellationToken cancellationToken)
    {
        await attachmentStorage.SoftDeleteAsync(request.AttachmentId, request.DeletedBy, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
