using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Application.DeploymentTrackers.Dto;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerUpdate;

internal sealed class AddTrackerUpdateCommandHandler(
    IDeploymentTrackerRepository trackerRepository,
    IAttachmentStorage attachmentStorage,
    IHtmlSanitizer sanitizer,
    TrackerAttachmentSettings settings,
    IEmailOutboxRepository outbox,
    DeploymentEmailBuilder emailBuilder,
    IUnitOfWork unitOfWork) : IRequestHandler<AddTrackerUpdateCommand, DeploymentTrackerDetailDto>
{
    public async Task<DeploymentTrackerDetailDto> Handle(
        AddTrackerUpdateCommand request,
        CancellationToken cancellationToken)
    {
        var tracker = await trackerRepository.GetByIdAsync(request.DeploymentTrackerId, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", request.DeploymentTrackerId);

        var detailsHtml = sanitizer.Sanitize(request.DetailsHtml);
        TrackerContentLimits.EnsureRichText(detailsHtml, nameof(request.DetailsHtml));
        var inlineImageIds = InlineImageScanner.FindAttachmentIds(detailsHtml);

        if (request.Attachments.Count + inlineImageIds.Count > settings.MaxFilesPerUpdate)
        {
            throw new ValidationException(
                nameof(request.Attachments),
                $"An update can carry at most {settings.MaxFilesPerUpdate} files, inline images included.");
        }

        // Inline images were uploaded earlier by the editor, so they already exist and are
        // checked before anything new is added to the change set.
        var inlineImages = new List<DeploymentTrackerAttachment>(inlineImageIds.Count);

        if (inlineImageIds.Count > 0)
        {
            var found = await trackerRepository.GetAttachmentsAsync(inlineImageIds, cancellationToken);

            foreach (var inlineId in inlineImageIds)
            {
                var inline = found.FirstOrDefault(attachment => attachment.Id == inlineId);

                // Only the uploader can embed their own image, and only once.
                if (inline is null || inline.IsDeleted || inline.UpdateId is not null ||
                    inline.UploadedBy != request.UpdatedById)
                {
                    throw new ValidationException(
                        nameof(request.DetailsHtml),
                        "An inline image is not available to this update. Upload it again before saving.");
                }

                // <img> may only point at an image, never at a PDF or an archive.
                if (!AttachmentPolicy.IsImage(inline.ContentType))
                {
                    throw new ValidationException(
                        nameof(request.DetailsHtml),
                        $"{inline.FileName} is not an image and cannot be embedded in the update text.");
                }

                inlineImages.Add(inline);
            }
        }

        var seq = await trackerRepository.GetNextUpdateSequenceAsync(tracker.Id, cancellationToken);

        var update = tracker.AddUpdate(
            seq,
            DateTime.UtcNow,
            request.UpdatedBy,
            request.UpdatedById,
            request.UpdatedByRole,
            request.Component,
            request.Status,
            request.Summary,
            detailsHtml,
            request.Notes);

        // New files are added to the same change set, so the update, its links and the
        // bytes are all written by the SaveChanges below.
        foreach (var file in request.Attachments)
        {
            update.Attach(attachmentStorage.Add(
                new AttachmentUpload(
                    UpdateId: null,
                    file.FileName,
                    file.ContentType,
                    file.Content,
                    file.Description,
                    request.UpdatedById)));
        }

        foreach (var inlineImage in inlineImages)
            update.Attach(inlineImage);

        // One outbox row per update, written by the SaveChanges below: the mail is part of
        // the change, not a follow-up that can be lost.
        outbox.Add(emailBuilder.QueueThreadMail(tracker, EmailOutboxKind.Update, update.Seq));

        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Re-read so the response carries the full thread in sequence order, not just the
        // part of the aggregate that this request happened to load.
        var saved = await trackerRepository.GetDetailAsync(tracker.Id, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker", tracker.Id);

        return DeploymentTrackerDtoFactory.Detail(saved);
    }
}
