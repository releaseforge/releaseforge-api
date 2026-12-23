using FluentValidation;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerRecipient;

internal sealed class AddTrackerRecipientCommandValidator : AbstractValidator<AddTrackerRecipientCommand>
{
    public AddTrackerRecipientCommandValidator()
    {
        RuleFor(x => x.TrackerId).NotEmpty();

        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(DeploymentTrackerRecipient.EmailMaxLength);

        RuleFor(x => x.Type).IsInEnum();
    }
}
