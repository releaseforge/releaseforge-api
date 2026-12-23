using FluentValidation;

namespace ReleaseForge.Application.Releases.Commands.UpdateRelease;

internal sealed class UpdateReleaseCommandValidator : AbstractValidator<UpdateReleaseCommand>
{
    public UpdateReleaseCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();

        RuleFor(x => x.Version)
            .NotEmpty()
            .MaximumLength(50);

        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(1000);

        RuleFor(x => x.Items)
            .Must(items => items is null ||
                items.Select(item => item.ServiceId).Distinct().Count() == items.Count)
            .WithMessage("Each service can appear only once in a release.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.ServiceId).NotEmpty();
            item.RuleFor(x => x.Version).NotEmpty().MaximumLength(50);
        });
    }
}
