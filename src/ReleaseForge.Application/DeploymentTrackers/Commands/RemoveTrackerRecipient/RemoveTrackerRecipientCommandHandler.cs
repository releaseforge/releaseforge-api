using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.RemoveTrackerRecipient;

internal sealed class RemoveTrackerRecipientCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IEmailOutboxRepository outbox,
    IUnitOfWork unitOfWork) : IRequestHandler<RemoveTrackerRecipientCommand, Unit>
{
    public async Task<Unit> Handle(
        RemoveTrackerRecipientCommand request,
        CancellationToken cancellationToken)
    {
        var tracker = await trackerRepository.GetByIdAsync(request.TrackerId, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", request.TrackerId);

        tracker.RemoveRecipient(request.RecipientId);

        await TrackerMailRecipients.RedirectPendingAsync(outbox, tracker, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Unit.Value;
    }
}
