using FluentValidation;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.RemoveTrackerRecipient;

internal sealed class RemoveTrackerRecipientCommandValidator : AbstractValidator<RemoveTrackerRecipientCommand>
{
    public RemoveTrackerRecipientCommandValidator()
    {
        RuleFor(x => x.TrackerId).NotEmpty();
        RuleFor(x => x.RecipientId).NotEmpty();
    }
}
