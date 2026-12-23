using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerRecipient;

internal sealed class AddTrackerRecipientCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IEmailOutboxRepository outbox,
    IUnitOfWork unitOfWork) : IRequestHandler<AddTrackerRecipientCommand, DeploymentTrackerRecipientDto>
{
    public async Task<DeploymentTrackerRecipientDto> Handle(
        AddTrackerRecipientCommand request,
        CancellationToken cancellationToken)
    {
        var tracker = await trackerRepository.GetByIdAsync(request.TrackerId, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", request.TrackerId);

        var recipient = tracker.AddRecipient(request.Email, request.Type);

        // Keep an already-queued reminder addressed to the current list.
        await TrackerMailRecipients.RedirectPendingAsync(outbox, tracker, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DeploymentTrackerDtoFactory.Recipient(recipient);
    }
}
