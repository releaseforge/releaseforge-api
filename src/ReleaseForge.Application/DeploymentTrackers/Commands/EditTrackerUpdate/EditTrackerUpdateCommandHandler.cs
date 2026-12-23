using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.EditTrackerUpdate;

internal sealed class EditTrackerUpdateCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IHtmlSanitizer sanitizer,
    IEmailOutboxRepository outbox,
    DeploymentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<EditTrackerUpdateCommand, DeploymentTrackerUpdateDto>
{
    public async Task<DeploymentTrackerUpdateDto> Handle(
        EditTrackerUpdateCommand request,
        CancellationToken cancellationToken)
    {
        var update = await trackerRepository.GetUpdateAsync(request.UpdateId, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker update", request.UpdateId);

        // Contributors may only correct their own posts; DevOps and Admin may correct anyone's.
        if (update.UpdatedByUserId != request.EditedById && !request.EditorCanEditAny)
        {
            throw new ForbiddenException(
                "Only the author of an update, DevOps or an administrator can edit it.");
        }

        if (update.RowVersion != request.RowVersion)
            throw new ConcurrencyConflictException();

        var detailsHtml = sanitizer.Sanitize(request.DetailsHtml);
        TrackerContentLimits.EnsureRichText(detailsHtml, nameof(request.DetailsHtml));

        // Edit writes the previous text into the version table before changing anything.
        update.Edit(
            request.Summary,
            detailsHtml,
            request.Notes,
            request.EditedById);

        // Default is no mail on edit: the thread already carries the update. When enabled,
        // a corrected copy is sent into the same thread.
        if (emailBuilder.Settings.EmailOnEdit)
        {
            var tracker = await trackerRepository.GetByIdAsync(update.DeploymentId, cancellationToken);

            if (tracker is not null)
                outbox.Add(emailBuilder.QueueThreadMail(tracker, EmailOutboxKind.Update, update.Seq));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DeploymentTrackerDtoFactory.Update(update);
    }
}
