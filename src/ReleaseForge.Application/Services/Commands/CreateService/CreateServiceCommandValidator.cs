using FluentValidation;

namespace ReleaseForge.Application.Services.Commands.CreateService;

internal sealed class CreateServiceCommandValidator : AbstractValidator<CreateServiceCommand>
{
    public CreateServiceCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Kind)
            .IsInEnum();

        RuleFor(x => x.Description)
            .MaximumLength(500);

        RuleFor(x => x.RepositoryUrl)
            .MaximumLength(500)
            .Must(BeHttpUrl)
            .WithMessage("Repository URL must be an absolute http or https URL.")
            .When(x => !string.IsNullOrWhiteSpace(x.RepositoryUrl));

        RuleFor(x => x.DefaultBranch)
            .MaximumLength(100);

        RuleFor(x => x.Path)
            .MaximumLength(200);
    }

    internal static bool BeHttpUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }
}
