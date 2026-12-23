using FluentValidation;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.CreateDeploymentTracker;

internal sealed class CreateDeploymentTrackerCommandValidator
    : AbstractValidator<CreateDeploymentTrackerCommand>
{
    public const int MaxRecipients = 50;

    public CreateDeploymentTrackerCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(DeploymentTracker.NameMaxLength);

        RuleFor(x => x.Description)
            .MaximumLength(4000);

        RuleFor(x => x.Environment)
            .NotEmpty()
            .MaximumLength(DeploymentTracker.EnvironmentMaxLength);

        RuleFor(x => x.ScheduledAtUtc)
            .NotEmpty()
            .WithMessage("A scheduled time is required.");

        RuleFor(x => x.CreatedBy)
            .NotEmpty();

        // Recipients may be empty: the configured default list is copied in that case.
        RuleFor(x => x.Recipients)
            .Must(recipients => recipients.Count <= MaxRecipients)
            .WithMessage($"At most {MaxRecipients} recipients are allowed.");

        RuleForEach(x => x.Recipients).ChildRules(recipient =>
        {
            recipient.RuleFor(r => r.Email)
                .NotEmpty()
                .EmailAddress()
                .MaximumLength(DeploymentTrackerRecipient.EmailMaxLength);

            recipient.RuleFor(r => r.Type).IsInEnum();
        });
    }
}
