using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentTrackers.Dto;

internal static class DeploymentTrackerDtoFactory
{
    public static DeploymentTrackerDto From(DeploymentTracker tracker, int updateCount) => new(
        tracker.Id,
        tracker.Name,
        tracker.Description,
        tracker.Environment,
        tracker.ScheduledAtUtc,
        tracker.StartedAtUtc,
        tracker.EndedAtUtc,
        tracker.Status.ToString(),
        tracker.ThreadRootMessageId,
        tracker.CreatedBy,
        tracker.CreatedAt,
        updateCount,
        tracker.Recipients.OrderBy(r => r.Email).Select(Recipient).ToList(),
        tracker.RowVersion);

    public static DeploymentTrackerDetailDto Detail(DeploymentTracker tracker) => new(
        tracker.Id,
        tracker.Name,
        tracker.Description,
        tracker.Environment,
        tracker.ScheduledAtUtc,
        tracker.StartedAtUtc,
        tracker.EndedAtUtc,
        tracker.Status.ToString(),
        tracker.ThreadRootMessageId,
        tracker.CreatedBy,
        tracker.CreatedAt,
        tracker.Recipients.OrderBy(r => r.Email).Select(Recipient).ToList(),
        tracker.Updates.OrderBy(u => u.Seq).Select(Update).ToList(),
        tracker.RowVersion);

    public static DeploymentTrackerUpdateDto Update(DeploymentTrackerUpdate update) => new(
        update.Id,
        update.Seq,
        update.TimeUtc,
        update.UpdatedBy,
        update.UpdatedByUserId,
        update.UpdatedByRole.ToString(),
        update.Component,
        update.Status.ToString(),
        update.Summary,
        update.DetailsHtml,
        update.Notes,
        update.Version,
        update.CreatedAt,
        update.Attachments
            .Where(a => !a.IsDeleted)
            .OrderBy(a => a.UploadedAt)
            .Select(Attachment)
            .ToList(),
        update.RowVersion);

    public static DeploymentTrackerAttachmentDto Attachment(DeploymentTrackerAttachment attachment) => new(
        attachment.Id,
        attachment.UpdateId,
        attachment.FileName,
        attachment.ContentType,
        attachment.SizeBytes,
        attachment.Sha256,
        attachment.Description,
        attachment.UploadedBy,
        attachment.UploadedAt,
        AttachmentPolicy.IsImage(attachment.ContentType),
        DeploymentTrackerPaths.AttachmentContentUrl(attachment.Id));

    public static DeploymentTrackerRecipientDto Recipient(DeploymentTrackerRecipient recipient) => new(
        recipient.Id,
        recipient.Email,
        recipient.Type.ToString());
}
