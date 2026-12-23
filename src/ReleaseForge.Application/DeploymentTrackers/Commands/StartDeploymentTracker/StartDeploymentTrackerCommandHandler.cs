using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.StartDeploymentTracker;

internal sealed class StartDeploymentTrackerCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IEmailOutboxRepository outbox,
    DeploymentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<StartDeploymentTrackerCommand, DeploymentTrackerDetailDto>
{
    /// <summary>Opening row of the thread: the first mail always carries one update.</summary>
    private const string OpeningSummary = "Deployment started";

    public async Task<DeploymentTrackerDetailDto> Handle(
        StartDeploymentTrackerCommand request,
        CancellationToken cancellationToken)
    {
        var tracker = await trackerRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", request.Id);

        tracker.Start();

        var seq = await trackerRepository.GetNextUpdateSequenceAsync(tracker.Id, cancellationToken);

        var opening = tracker.AddUpdate(
            seq,
            DateTime.UtcNow,
            request.StartedBy,
            request.StartedById,
            DeploymentUpdateAuthorRole.DevOps,
            component: null,
            DeploymentUpdateStatus.InProgress,
            OpeningSummary,
            detailsHtml: null,
            notes: null);

        // The reminder is pointless once the deployment is under way; park it before it fires.
        var pending = await outbox.GetPendingForTrackerAsync(tracker.Id, cancellationToken);

        foreach (var reminder in pending.Where(message => message.Kind == EmailOutboxKind.Reminder))
            reminder.Cancel("The deployment started before the reminder was due.", DateTime.UtcNow);

        // First mail of the thread: it fixes the Message-ID later mails reply to.
        outbox.Add(emailBuilder.QueueThreadMail(tracker, EmailOutboxKind.Started, opening.Seq));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var started = await trackerRepository.GetDetailAsync(tracker.Id, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", tracker.Id);

        return DeploymentTrackerDtoFactory.Detail(started);
    }
}
