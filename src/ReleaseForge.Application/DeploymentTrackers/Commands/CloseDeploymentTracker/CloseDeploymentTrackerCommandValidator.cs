using FluentValidation;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.CloseDeploymentTracker;

internal sealed class CloseDeploymentTrackerCommandValidator
    : AbstractValidator<CloseDeploymentTrackerCommand>
{
    public CloseDeploymentTrackerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.Status)
            .IsInEnum()
            .Must(status => status is DeploymentTrackerStatus.Success
                or DeploymentTrackerStatus.Failed
                or DeploymentTrackerStatus.RolledBack)
            .WithMessage("A deployment closes as Success, Failed or RolledBack.");
    }
}
