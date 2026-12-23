using FluentValidation;
using ReleaseForge.Application.Services.Commands.CreateService;

namespace ReleaseForge.Application.Services.Commands.UpdateService;

internal sealed class UpdateServiceCommandValidator : AbstractValidator<UpdateServiceCommand>
{
    public UpdateServiceCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Kind)
            .IsInEnum();

        RuleFor(x => x.Description)
            .MaximumLength(500);

        RuleFor(x => x.RepositoryUrl)
            .MaximumLength(500)
            .Must(CreateServiceCommandValidator.BeHttpUrl)
            .WithMessage("Repository URL must be an absolute http or https URL.")
            .When(x => !string.IsNullOrWhiteSpace(x.RepositoryUrl));

        RuleFor(x => x.DefaultBranch)
            .MaximumLength(100);

        RuleFor(x => x.Path)
            .MaximumLength(200);
    }
}
