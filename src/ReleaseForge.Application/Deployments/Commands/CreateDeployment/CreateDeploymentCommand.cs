using MediatR;
using ReleaseForge.Application.Deployments.Dto;

namespace ReleaseForge.Application.Deployments.Commands.CreateDeployment;

public sealed record CreateDeploymentCommand(
    Guid ServiceId,
    Guid? ReleaseId,
    Guid EnvironmentId,
    string? Version) : IRequest<DeploymentDto>;
