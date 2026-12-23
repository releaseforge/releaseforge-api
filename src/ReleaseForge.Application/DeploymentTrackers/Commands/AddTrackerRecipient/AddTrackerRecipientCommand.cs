using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerRecipient;

public sealed record AddTrackerRecipientCommand(
    Guid TrackerId,
    string Email,
    DeploymentRecipientType Type) : IRequest<DeploymentTrackerRecipientDto>;
