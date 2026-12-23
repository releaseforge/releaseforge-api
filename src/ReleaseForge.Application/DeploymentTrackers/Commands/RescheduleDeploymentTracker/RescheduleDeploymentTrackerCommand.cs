using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.RescheduleDeploymentTracker;

/// <summary>Moves a scheduled deployment and recomputes its pending reminder.</summary>
public sealed record RescheduleDeploymentTrackerCommand(
    Guid Id,
    DateTime ScheduledAtUtc,
    uint RowVersion) : IRequest<DeploymentTrackerDetailDto>;
