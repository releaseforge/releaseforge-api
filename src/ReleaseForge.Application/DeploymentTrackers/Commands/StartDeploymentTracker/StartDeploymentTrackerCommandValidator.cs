using FluentValidation;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.StartDeploymentTracker;

internal sealed class StartDeploymentTrackerCommandValidator
    : AbstractValidator<StartDeploymentTrackerCommand>
{
    public StartDeploymentTrackerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.StartedById).NotEmpty();

        RuleFor(x => x.StartedBy)
            .NotEmpty()
            .MaximumLength(DeploymentTrackerUpdate.UpdatedByMaxLength);
    }
}
