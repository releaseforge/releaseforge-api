using FluentValidation;
using ReleaseForge.Application.DeploymentTrackers.Attachments;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.UploadTrackerAttachment;

internal sealed class UploadTrackerAttachmentCommandValidator
    : AbstractValidator<UploadTrackerAttachmentCommand>
{
    public UploadTrackerAttachmentCommandValidator(TrackerAttachmentSettings settings)
    {
        RuleFor(x => x.UploadedBy).NotEmpty();

        RuleFor(x => x.Description)
            .MaximumLength(500);

        RuleFor(x => x).Custom((command, context) =>
        {
            var error = AttachmentPolicy.Validate(
                command.FileName,
                command.ContentType,
                command.Content?.LongLength ?? 0,
                settings);

            if (error is not null)
            {
                context.AddFailure(nameof(command.FileName), error);
                return;
            }

            if (!AttachmentPolicy.MatchesSignature(command.FileName, command.ContentType, command.Content))
                context.AddFailure(nameof(command.FileName), $"The content of {command.FileName} does not match its extension or content type.");
        });
    }
}
