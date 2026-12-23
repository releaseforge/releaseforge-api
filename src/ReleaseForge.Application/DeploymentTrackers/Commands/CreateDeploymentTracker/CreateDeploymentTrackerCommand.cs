using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.CreateDeploymentTracker;

public sealed record DeploymentRecipientInput(string Email, DeploymentRecipientType Type);

public sealed record CreateDeploymentTrackerCommand(
    string Name,
    string? Description,
    string Environment,
    DateTime ScheduledAtUtc,
    Guid CreatedBy,
    IReadOnlyList<DeploymentRecipientInput> Recipients) : IRequest<DeploymentTrackerDto>;
