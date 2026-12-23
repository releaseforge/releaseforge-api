using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.CloseDeploymentTracker;

internal sealed class CloseDeploymentTrackerCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IEmailOutboxRepository outbox,
    DeploymentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<CloseDeploymentTrackerCommand, DeploymentTrackerDetailDto>
{
    public async Task<DeploymentTrackerDetailDto> Handle(
        CloseDeploymentTrackerCommand request,
        CancellationToken cancellationToken)
    {
        var tracker = await trackerRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", request.Id);

        tracker.Close(request.Status);

        // Final mail: banner, the full table, and every detail block.
        outbox.Add(emailBuilder.QueueThreadMail(tracker, EmailOutboxKind.Closed));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var closed = await trackerRepository.GetDetailAsync(tracker.Id, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", request.Id);

        return DeploymentTrackerDtoFactory.Detail(closed);
    }
}
