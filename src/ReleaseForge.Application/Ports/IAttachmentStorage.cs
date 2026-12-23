using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Ports;

/// <summary>A file about to be persisted. <paramref name="UpdateId"/> is null for inline editor images.</summary>
public sealed record AttachmentUpload(
    Guid? UpdateId,
    string FileName,
    string ContentType,
    byte[] Content,
    string? Description,
    Guid UploadedBy);

/// <summary>File bytes plus what the response needs for its headers.</summary>
public sealed record AttachmentContent(
    string FileName,
    string ContentType,
    long SizeBytes,
    byte[] Content);

/// <summary>
/// File storage of tracker attachments. The current implementation keeps the bytes in
/// PostgreSQL; moving to Azure Blob is a new implementation, not a handler change.
/// </summary>
public interface IAttachmentStorage
{
    /// <summary>
    /// Adds the metadata row and its bytes to the pending change set and returns the
    /// attachment. The handler commits, so the bytes and the update that references them
    /// always land in the same transaction.
    /// </summary>
    DeploymentTrackerAttachment Add(AttachmentUpload upload);

    /// <summary>Reads one attachment without tracking. Null when missing or soft deleted.</summary>
    Task<AttachmentContent?> OpenReadAsync(
        Guid attachmentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the attachment deleted. The caller commits; the bytes stay for audit until the
    /// purge job removes them.
    /// </summary>
    Task SoftDeleteAsync(
        Guid attachmentId,
        Guid deletedBy,
        CancellationToken cancellationToken = default);
}
