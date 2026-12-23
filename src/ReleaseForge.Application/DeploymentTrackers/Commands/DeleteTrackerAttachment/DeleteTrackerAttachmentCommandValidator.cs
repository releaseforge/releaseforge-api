using FluentValidation;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.DeleteTrackerAttachment;

internal sealed class DeleteTrackerAttachmentCommandValidator
    : AbstractValidator<DeleteTrackerAttachmentCommand>
{
    public DeleteTrackerAttachmentCommandValidator()
    {
        RuleFor(x => x.AttachmentId).NotEmpty();
        RuleFor(x => x.DeletedBy).NotEmpty();
    }
}
