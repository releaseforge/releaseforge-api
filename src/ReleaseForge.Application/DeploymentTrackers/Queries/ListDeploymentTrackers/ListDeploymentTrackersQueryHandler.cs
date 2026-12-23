using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Queries.ListDeploymentTrackers;

internal sealed class ListDeploymentTrackersQueryHandler(
    IDeploymentTrackerRepository trackerRepository)
    : IRequestHandler<ListDeploymentTrackersQuery, List<DeploymentTrackerDto>>
{
    public async Task<List<DeploymentTrackerDto>> Handle(
        ListDeploymentTrackersQuery request,
        CancellationToken cancellationToken)
    {
        var trackers = await trackerRepository.GetAllAsync(request.Status, cancellationToken);
        if (trackers.Count == 0)
            return [];

        var counts = await trackerRepository.GetUpdateCountsAsync(
            trackers.Select(tracker => tracker.Id).ToList(),
            cancellationToken);

        return trackers
            .Select(tracker => DeploymentTrackerDtoFactory.From(
                tracker,
                counts.TryGetValue(tracker.Id, out var count) ? count : 0))
            .ToList();
    }
}
