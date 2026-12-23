using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.CreateDeploymentTracker;

internal sealed class CreateDeploymentTrackerCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IEmailOutboxRepository outbox,
    DeploymentEmailBuilder emailBuilder,
    DeploymentEmailDefaults defaultRecipients,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateDeploymentTrackerCommand, DeploymentTrackerDto>
{
    public async Task<DeploymentTrackerDto> Handle(
        CreateDeploymentTrackerCommand request,
        CancellationToken cancellationToken)
    {
        var recipients = ResolveRecipients(request);

        var tracker = new DeploymentTracker(
            request.Name,
            request.Description,
            request.Environment,
            request.ScheduledAtUtc,
            request.CreatedBy,
            recipients);

        trackerRepository.Add(tracker);

        // The reminder is queued in the same save. It stays pending until ten minutes before
        // the start, and the unique index guarantees it can never be sent twice.
        outbox.Add(emailBuilder.QueueReminder(tracker));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DeploymentTrackerDtoFactory.From(tracker, 0);
    }

    /// <summary>
    /// Uses the recipients from the request, or the configured default list when the request
    /// names none.
    /// </summary>
    private IReadOnlyList<(string Email, DeploymentRecipientType Type)> ResolveRecipients(
        CreateDeploymentTrackerCommand request)
    {
        if (request.Recipients.Count > 0)
        {
            return request.Recipients
                .Select(recipient => (recipient.Email, recipient.Type))
                .ToList();
        }

        var defaults = defaultRecipients.To
            .Select(email => (email, DeploymentRecipientType.To))
            .Concat(defaultRecipients.Cc.Select(email => (email, DeploymentRecipientType.Cc)))
            .ToList();

        if (defaults.Count == 0)
        {
            throw new ValidationException(
                nameof(request.Recipients),
                "At least one recipient is required, and no default recipients are configured.");
        }

        return defaults;
    }
}
