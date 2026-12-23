namespace ReleaseForge.Domain.Entities;

/// <summary>One service version included in a product release.</summary>
public class ReleaseItem
{
    public Guid ReleaseId { get; private set; }
    public Guid ServiceId { get; private set; }
    public string ServiceVersion { get; private set; } = string.Empty;

    private ReleaseItem() { }

    internal ReleaseItem(Guid releaseId, Guid serviceId, string version)
    {
        ReleaseId = releaseId;
        ServiceId = serviceId;
        SetVersion(version);
    }

    internal void SetVersion(string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        ServiceVersion = version.Trim();
    }
}
