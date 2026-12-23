using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Domain.Entities;

/// <summary>
/// One timestamped post on a tracked deployment. Edits never overwrite the original
/// text: every edit appends a <see cref="DeploymentTrackerUpdateVersion"/> snapshot.
/// </summary>
public class DeploymentTrackerUpdate
{
    public const int SummaryMaxLength = 150;
    public const int ComponentMaxLength = 100;
    public const int UpdatedByMaxLength = 200;

    public Guid Id { get; private set; }
    public Guid DeploymentId { get; private set; }

    /// <summary>Position in the deployment, starting at 1. Also the Ref column in the mail.</summary>
    public int Seq { get; private set; }

    public DateTime TimeUtc { get; private set; }
    public string UpdatedBy { get; private set; } = string.Empty;

    /// <summary>Identity user who posted the update. Author-only editing depends on it.</summary>
    public Guid UpdatedByUserId { get; private set; }

    public DeploymentUpdateAuthorRole UpdatedByRole { get; private set; }
    public string? Component { get; private set; }
    public DeploymentUpdateStatus Status { get; private set; }
    public string Summary { get; private set; } = string.Empty;

    /// <summary>Rich text, already sanitized against the allowlist by the application layer.</summary>
    public string? DetailsHtml { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Current revision, starting at 1. Increments on every edit.</summary>
    public int Version { get; private set; }

    public DateTime CreatedAt { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c> concurrency token.</summary>
    public uint RowVersion { get; private set; }

    private readonly List<DeploymentTrackerUpdateVersion> _versions = [];
    public IReadOnlyCollection<DeploymentTrackerUpdateVersion> Versions => _versions.AsReadOnly();

    private readonly List<DeploymentTrackerAttachment> _attachments = [];
    public IReadOnlyCollection<DeploymentTrackerAttachment> Attachments => _attachments.AsReadOnly();

    private DeploymentTrackerUpdate() { }

    internal DeploymentTrackerUpdate(
        Guid deploymentId,
        int seq,
        DateTime timeUtc,
        string updatedBy,
        Guid updatedByUserId,
        DeploymentUpdateAuthorRole updatedByRole,
        string? component,
        DeploymentUpdateStatus status,
        string summary,
        string? detailsHtml,
        string? notes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(updatedBy);

        if (updatedByUserId == Guid.Empty)
            throw new ArgumentException("The author is required.", nameof(updatedByUserId));

        ArgumentException.ThrowIfNullOrWhiteSpace(summary);

        var trimmedUpdatedBy = updatedBy.Trim();
        if (trimmedUpdatedBy.Length > UpdatedByMaxLength)
            throw new ArgumentException(
                $"The author cannot exceed {UpdatedByMaxLength} characters.", nameof(updatedBy));

        var trimmedComponent = component?.Trim();
        if (trimmedComponent?.Length > ComponentMaxLength)
            throw new ArgumentException(
                $"The component cannot exceed {ComponentMaxLength} characters.", nameof(component));

        var trimmedSummary = summary.Trim();
        if (trimmedSummary.Length > SummaryMaxLength)
            throw new ArgumentException(
                $"The summary cannot exceed {SummaryMaxLength} characters.", nameof(summary));

        Id = Guid.NewGuid();
        DeploymentId = deploymentId;
        Seq = seq;
        TimeUtc = timeUtc.Kind switch
        {
            DateTimeKind.Utc => timeUtc,
            DateTimeKind.Local => timeUtc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(timeUtc, DateTimeKind.Utc)
        };
        UpdatedBy = trimmedUpdatedBy;
        UpdatedByUserId = updatedByUserId;
        UpdatedByRole = updatedByRole;
        Component = string.IsNullOrWhiteSpace(trimmedComponent) ? null : trimmedComponent;
        Status = status;
        Summary = trimmedSummary;
        DetailsHtml = string.IsNullOrWhiteSpace(detailsHtml) ? null : detailsHtml;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        Version = 1;
        CreatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Applies an edit, first storing the current text as a version row so the
    /// previous content stays auditable.
    /// </summary>
    public void Edit(string summary, string? detailsHtml, string? notes, Guid editedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);

        if (editedBy == Guid.Empty)
            throw new ArgumentException("Edited by is required.", nameof(editedBy));

        var trimmedSummary = summary.Trim();
        if (trimmedSummary.Length > SummaryMaxLength)
            throw new ArgumentException(
                $"The summary cannot exceed {SummaryMaxLength} characters.", nameof(summary));

        _versions.Add(new DeploymentTrackerUpdateVersion(
            Id, Version, Summary, DetailsHtml, Notes, editedBy));

        Summary = trimmedSummary;
        DetailsHtml = string.IsNullOrWhiteSpace(detailsHtml) ? null : detailsHtml;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        Version++;
    }

    /// <summary>
    /// Replaces stored rich text with its sanitized form during the idempotent storage
    /// backfill. Returns false when the value is unchanged.
    /// </summary>
    public bool ApplySanitizedDetails(string? sanitizedHtml)
    {
        var next = string.IsNullOrWhiteSpace(sanitizedHtml) ? null : sanitizedHtml;
        if (string.Equals(DetailsHtml, next, StringComparison.Ordinal))
            return false;

        DetailsHtml = next;
        return true;
    }

    /// <summary>Links an already uploaded attachment to this update.</summary>
    public void Attach(DeploymentTrackerAttachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);

        if (attachment.IsDeleted)
            throw new InvalidOperationException("A deleted attachment cannot be linked to an update.");

        attachment.AttachTo(Id);

        if (!_attachments.Contains(attachment))
            _attachments.Add(attachment);
    }
}
