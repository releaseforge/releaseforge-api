using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.RescheduleDeploymentTracker;

internal sealed class RescheduleDeploymentTrackerCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IEmailOutboxRepository outbox,
    DeploymentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<RescheduleDeploymentTrackerCommand, DeploymentTrackerDetailDto>
{
    public async Task<DeploymentTrackerDetailDto> Handle(
        RescheduleDeploymentTrackerCommand request,
        CancellationToken cancellationToken)
    {
        var tracker = await trackerRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", request.Id);

        if (tracker.RowVersion != request.RowVersion)
            throw new ConcurrencyConflictException();

        tracker.Reschedule(request.ScheduledAtUtc);

        // The reminder row is unique per tracker, so it is rewritten in place instead of
        // inserting a second one. Its due time follows the new schedule.
        var pending = await outbox.GetPendingForTrackerAsync(tracker.Id, cancellationToken);

        foreach (var reminder in pending.Where(message => message.Kind == EmailOutboxKind.Reminder))
            emailBuilder.RefreshReminder(reminder, tracker);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var saved = await trackerRepository.GetDetailAsync(tracker.Id, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", tracker.Id);

        return DeploymentTrackerDtoFactory.Detail(saved);
    }
}
