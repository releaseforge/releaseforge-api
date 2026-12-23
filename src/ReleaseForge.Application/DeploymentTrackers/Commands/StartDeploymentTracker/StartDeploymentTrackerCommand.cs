using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.StartDeploymentTracker;

public sealed record StartDeploymentTrackerCommand(
    Guid Id,
    Guid StartedById,
    string StartedBy) : IRequest<DeploymentTrackerDetailDto>;
