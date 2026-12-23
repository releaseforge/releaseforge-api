using FluentValidation;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.EditTrackerUpdate;

internal sealed class EditTrackerUpdateCommandValidator : AbstractValidator<EditTrackerUpdateCommand>
{
    public EditTrackerUpdateCommandValidator()
    {
        RuleFor(x => x.UpdateId).NotEmpty();
        RuleFor(x => x.EditedById).NotEmpty();

        RuleFor(x => x.Summary)
            .NotEmpty()
            .MaximumLength(DeploymentTrackerUpdate.SummaryMaxLength);

        RuleFor(x => x.DetailsHtml).Custom((html, context) =>
        {
            var error = TrackerContentLimits.GetRichTextError(html);
            if (error is not null)
                context.AddFailure(error);
        });

        RuleFor(x => x.Notes)
            .MaximumLength(TrackerContentLimits.MaxNotesLength);

        RuleFor(x => x.RowVersion)
            .NotEmpty()
            .WithMessage("The row version is required.");
    }
}
