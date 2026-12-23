namespace ReleaseForge.Domain.Entities;

/// <summary>
/// Metadata of a file posted with a tracker update. The bytes live in
/// <see cref="DeploymentTrackerAttachmentContent"/> so list and detail queries
/// never load them. Deletes are soft; rows are kept for audit.
/// </summary>
public class DeploymentTrackerAttachment
{
    public const int FileNameMaxLength = 260;
    public const int ContentTypeMaxLength = 100;
    public const int Sha256MaxLength = 64;
    public const int DescriptionMaxLength = 500;

    public Guid Id { get; private set; }

    /// <summary>Null until the update that references the file is saved (inline editor images).</summary>
    public Guid? UpdateId { get; private set; }

    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Guid UploadedBy { get; private set; }
    public DateTime UploadedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public Guid? DeletedBy { get; private set; }
    public DateTime? DeletedAt { get; private set; }

    private DeploymentTrackerAttachment() { }

    public DeploymentTrackerAttachment(
        Guid? updateId,
        string fileName,
        string contentType,
        long sizeBytes,
        string sha256,
        string? description,
        Guid uploadedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256);

        if (sizeBytes <= 0)
            throw new ArgumentException("The file is empty.", nameof(sizeBytes));

        if (uploadedBy == Guid.Empty)
            throw new ArgumentException("Uploaded by is required.", nameof(uploadedBy));

        var trimmedName = Path.GetFileName(fileName.Trim());
        if (trimmedName.Length > FileNameMaxLength)
            throw new ArgumentException(
                $"The file name cannot exceed {FileNameMaxLength} characters.", nameof(fileName));

        var trimmedDescription = description?.Trim();
        if (trimmedDescription?.Length > DescriptionMaxLength)
            throw new ArgumentException(
                $"The description cannot exceed {DescriptionMaxLength} characters.", nameof(description));

        Id = Guid.NewGuid();
        UpdateId = updateId;
        FileName = trimmedName;
        ContentType = contentType.Trim().ToLowerInvariant();
        SizeBytes = sizeBytes;
        Sha256 = sha256.Trim().ToLowerInvariant();
        Description = string.IsNullOrWhiteSpace(trimmedDescription) ? null : trimmedDescription;
        UploadedBy = uploadedBy;
        UploadedAt = DateTime.UtcNow;
    }

    internal void AttachTo(Guid updateId)
    {
        if (updateId == Guid.Empty)
            throw new ArgumentException("Update id is required.", nameof(updateId));

        if (UpdateId == updateId)
            return;

        if (UpdateId is not null)
            throw new InvalidOperationException("The attachment already belongs to another update.");

        UpdateId = updateId;
    }

    /// <summary>Marks the file deleted. The metadata row and its content stay for audit.</summary>
    public void SoftDelete(Guid deletedBy)
    {
        if (deletedBy == Guid.Empty)
            throw new ArgumentException("Deleted by is required.", nameof(deletedBy));

        if (IsDeleted)
            return;

        IsDeleted = true;
        DeletedBy = deletedBy;
        DeletedAt = DateTime.UtcNow;
    }
}

/// <summary>
/// The bytes of an attachment, one row per attachment. Only the download handler
/// and the storage implementation read this table.
/// </summary>
public class DeploymentTrackerAttachmentContent
{
    public Guid AttachmentId { get; private set; }
    public byte[] Content { get; private set; } = [];

    private DeploymentTrackerAttachmentContent() { }

    public DeploymentTrackerAttachmentContent(Guid attachmentId, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (attachmentId == Guid.Empty)
            throw new ArgumentException("Attachment id is required.", nameof(attachmentId));

        AttachmentId = attachmentId;
        Content = content;
    }
}
