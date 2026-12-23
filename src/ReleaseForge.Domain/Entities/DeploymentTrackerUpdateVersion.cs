namespace ReleaseForge.Domain.Entities;

/// <summary>
/// Immutable snapshot of an update as it looked before an edit. Versions are
/// append-only: no edit rewrites them; only the security backfill may sanitize old HTML.
/// </summary>
public class DeploymentTrackerUpdateVersion
{
    public Guid UpdateId { get; private set; }

    /// <summary>The revision this snapshot replaced.</summary>
    public int Version { get; private set; }

    public string SummaryOld { get; private set; } = string.Empty;
    public string? DetailsHtmlOld { get; private set; }
    public string? NotesOld { get; private set; }
    public Guid EditedBy { get; private set; }
    public DateTime EditedAt { get; private set; }

    private DeploymentTrackerUpdateVersion() { }

    internal DeploymentTrackerUpdateVersion(
        Guid updateId,
        int version,
        string summaryOld,
        string? detailsHtmlOld,
        string? notesOld,
        Guid editedBy)
    {
        UpdateId = updateId;
        Version = version;
        SummaryOld = summaryOld;
        DetailsHtmlOld = detailsHtmlOld;
        NotesOld = notesOld;
        EditedBy = editedBy;
        EditedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Replaces the historical rich text with its sanitized form during the idempotent
    /// storage backfill. Returns false when the value is unchanged.
    /// </summary>
    public bool ApplySanitizedDetails(string? sanitizedHtml)
    {
        var next = string.IsNullOrWhiteSpace(sanitizedHtml) ? null : sanitizedHtml;
        if (string.Equals(DetailsHtmlOld, next, StringComparison.Ordinal))
            return false;

        DetailsHtmlOld = next;
        return true;
    }
}
