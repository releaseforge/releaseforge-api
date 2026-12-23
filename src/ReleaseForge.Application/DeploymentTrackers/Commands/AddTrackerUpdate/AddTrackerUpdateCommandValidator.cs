using FluentValidation;
using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerUpdate;

internal sealed class AddTrackerUpdateCommandValidator : AbstractValidator<AddTrackerUpdateCommand>
{
    public AddTrackerUpdateCommandValidator(TrackerAttachmentSettings settings)
    {
        RuleFor(x => x.DeploymentTrackerId).NotEmpty();
        RuleFor(x => x.UpdatedById).NotEmpty();

        RuleFor(x => x.UpdatedBy)
            .NotEmpty()
            .MaximumLength(DeploymentTrackerUpdate.UpdatedByMaxLength);

        RuleFor(x => x.UpdatedByRole).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();

        RuleFor(x => x.Component)
            .MaximumLength(DeploymentTrackerUpdate.ComponentMaxLength);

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

        RuleFor(x => x.Attachments)
            .Must(attachments => attachments.Count <= settings.MaxFilesPerUpdate)
            .WithMessage($"An update can carry at most {settings.MaxFilesPerUpdate} files.");

        RuleForEach(x => x.Attachments).Custom((file, context) =>
        {
            var error = AttachmentPolicy.Validate(
                file.FileName,
                file.ContentType,
                file.Content?.LongLength ?? 0,
                settings);

            if (error is not null)
            {
                context.AddFailure(error);
                return;
            }

            if (!AttachmentPolicy.MatchesSignature(file.FileName, file.ContentType, file.Content))
                context.AddFailure($"The content of {file.FileName} does not match its extension or content type.");
        });
    }
}
