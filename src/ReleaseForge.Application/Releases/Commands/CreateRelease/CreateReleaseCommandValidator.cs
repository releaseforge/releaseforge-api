using FluentValidation;

namespace ReleaseForge.Application.Releases.Commands.CreateRelease;

internal sealed class CreateReleaseCommandValidator : AbstractValidator<CreateReleaseCommand>
{
    public CreateReleaseCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();

        RuleFor(x => x.Version)
            .NotEmpty()
            .MaximumLength(50);

        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(1000);

        RuleFor(x => x.Items)
            .NotNull()
            .NotEmpty()
            .WithMessage("A release must contain at least one service version.");

        RuleFor(x => x.Items)
            .Must(items => items.Select(item => item.ServiceId).Distinct().Count() == items.Count)
            .When(x => x.Items is not null)
            .WithMessage("Each service can appear only once in a release.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.ServiceId).NotEmpty();
            item.RuleFor(x => x.Version).NotEmpty().MaximumLength(50);
        });
    }
}
