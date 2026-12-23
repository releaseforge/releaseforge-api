using FluentValidation;

namespace ReleaseForge.Application.Deployments.Commands.CreateDeployment;

internal sealed class CreateDeploymentCommandValidator : AbstractValidator<CreateDeploymentCommand>
{
    public CreateDeploymentCommandValidator()
    {
        RuleFor(x => x.ServiceId).NotEmpty();
        RuleFor(x => x.EnvironmentId).NotEmpty();
        RuleFor(x => x.Version).MaximumLength(50);
    }
}
