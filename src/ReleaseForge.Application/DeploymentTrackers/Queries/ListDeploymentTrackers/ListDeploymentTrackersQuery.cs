using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Queries.ListDeploymentTrackers;

public sealed record ListDeploymentTrackersQuery(
    DeploymentTrackerStatus? Status) : IRequest<List<DeploymentTrackerDto>>;
