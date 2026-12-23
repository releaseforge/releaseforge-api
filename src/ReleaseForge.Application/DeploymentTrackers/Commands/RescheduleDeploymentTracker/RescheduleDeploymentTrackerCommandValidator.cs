using FluentValidation;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.RescheduleDeploymentTracker;

internal sealed class RescheduleDeploymentTrackerCommandValidator
    : AbstractValidator<RescheduleDeploymentTrackerCommand>
{
    public RescheduleDeploymentTrackerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.ScheduledAtUtc)
            .NotEmpty()
            .WithMessage("A scheduled time is required.");

        RuleFor(x => x.RowVersion)
            .NotEmpty()
            .WithMessage("The row version is required.");
    }
}
