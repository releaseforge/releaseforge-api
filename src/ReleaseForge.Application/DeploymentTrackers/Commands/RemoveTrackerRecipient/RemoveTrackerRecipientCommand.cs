using MediatR;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.RemoveTrackerRecipient;

public sealed record RemoveTrackerRecipientCommand(Guid TrackerId, Guid RecipientId) : IRequest<Unit>;
