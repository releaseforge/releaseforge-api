using MediatR;
using ReleaseForge.Application.DeploymentRequests.Dto;

namespace ReleaseForge.Application.DeploymentRequests.Commands.DecideDeploymentRequest;

public sealed record DecideDeploymentRequestCommand(
    Guid Id,
    string Status,
    Guid DecidedById,
    string? Note,
    bool IsAdmin = false) : IRequest<DeploymentRequestDto>;
