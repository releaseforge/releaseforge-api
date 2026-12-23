using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Queries.GetDeploymentTracker;

internal sealed class GetDeploymentTrackerQueryHandler(
    IDeploymentTrackerRepository trackerRepository) : IRequestHandler<GetDeploymentTrackerQuery, DeploymentTrackerDetailDto?>
{
    public async Task<DeploymentTrackerDetailDto?> Handle(
        GetDeploymentTrackerQuery request,
        CancellationToken cancellationToken)
    {
        // The repository loads updates and attachment metadata, never attachment bytes.
        var tracker = await trackerRepository.GetDetailAsync(request.Id, cancellationToken);

        return tracker is null ? null : DeploymentTrackerDtoFactory.Detail(tracker);
    }
}
