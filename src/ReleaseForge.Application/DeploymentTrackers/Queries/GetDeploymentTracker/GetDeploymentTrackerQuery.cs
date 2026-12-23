using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;

namespace ReleaseForge.Application.DeploymentTrackers.Queries.GetDeploymentTracker;

public sealed record GetDeploymentTrackerQuery(Guid Id) : IRequest<DeploymentTrackerDetailDto?>;
