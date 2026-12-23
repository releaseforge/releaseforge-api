using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Infrastructure.Persistence;

namespace ReleaseForge.Infrastructure.Storage;

/// <summary>
/// Keeps attachment bytes in PostgreSQL. Metadata and content are added to the same
/// change set and are written by the handler's single SaveChanges, so a request either
/// persists both rows or neither.
/// </summary>
internal sealed class DbAttachmentStorage(AppDbContext context) : IAttachmentStorage
{
    public DeploymentTrackerAttachment Add(AttachmentUpload upload)
    {
        ArgumentNullException.ThrowIfNull(upload);

        var sha256 = Convert.ToHexStringLower(SHA256.HashData(upload.Content));

        var attachment = new DeploymentTrackerAttachment(
            upload.UpdateId,
            upload.FileName,
            upload.ContentType,
            upload.Content.LongLength,
            sha256,
            upload.Description,
            upload.UploadedBy);

        context.DeploymentTrackerAttachments.Add(attachment);
        context.DeploymentTrackerAttachmentContents.Add(
            new DeploymentTrackerAttachmentContent(attachment.Id, upload.Content));

        return attachment;
    }

    public async Task<AttachmentContent?> OpenReadAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        // Headers first: metadata only, never the bytes.
        var metadata = await context.DeploymentTrackerAttachments
            .AsNoTracking()
            .Where(attachment => attachment.Id == attachmentId && !attachment.IsDeleted)
            .Select(attachment => new { attachment.FileName, attachment.ContentType, attachment.SizeBytes })
            .FirstOrDefaultAsync(cancellationToken);

        if (metadata is null)
            return null;

        // Exactly one attachment, one column, no tracking.
        var content = await context.DeploymentTrackerAttachmentContents
            .AsNoTracking()
            .Where(stored => stored.AttachmentId == attachmentId)
            .Select(stored => stored.Content)
            .FirstOrDefaultAsync(cancellationToken);

        return content is null
            ? null
            : new AttachmentContent(metadata.FileName, metadata.ContentType, metadata.SizeBytes, content);
    }

    public async Task SoftDeleteAsync(
        Guid attachmentId,
        Guid deletedBy,
        CancellationToken cancellationToken = default)
    {
        var attachment = await context.DeploymentTrackerAttachments
            .FirstOrDefaultAsync(candidate => candidate.Id == attachmentId, cancellationToken)
            ?? throw new NotFoundException("Deployment tracker attachment", attachmentId);

        attachment.SoftDelete(deletedBy);
    }
}
