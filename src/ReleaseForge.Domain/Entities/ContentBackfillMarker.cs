namespace ReleaseForge.Domain.Entities;

/// <summary>
/// Records that a one-shot startup hardening pass has completed, so later restarts do not
/// rescan every table.
/// </summary>
public class ContentBackfillMarker
{
    public const string StartupContentKey = "startup-content-hardening-v1";

    public string Name { get; private set; } = string.Empty;
    public DateTime CompletedAtUtc { get; private set; }

    private ContentBackfillMarker() { }

    public ContentBackfillMarker(string name, DateTime completedAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name;
        CompletedAtUtc = completedAtUtc;
    }
}
