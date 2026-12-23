using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.CloseDeploymentTracker;

public sealed record CloseDeploymentTrackerCommand(
    Guid Id,
    DeploymentTrackerStatus Status) : IRequest<DeploymentTrackerDetailDto>;
