using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Domain.Entities;

/// <summary>
/// Product-level bundle of service versions. A deployment then moves a single
/// service version to a single environment.
/// </summary>
public class Release
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string Version { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public ReleaseStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ReleasedAt { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c> concurrency token.</summary>
    public uint RowVersion { get; private set; }

    private readonly List<ReleaseItem> _items = [];
    public IReadOnlyCollection<ReleaseItem> Items => _items.AsReadOnly();

    private Release() { }

    public Release(Guid productId, string version, string title, string? description)
    {
        Id = Guid.NewGuid();
        ProductId = productId;
        SetVersion(version);
        SetTitle(title);
        Description = description;
        Status = ReleaseStatus.Draft;
        CreatedAt = DateTime.UtcNow;
    }

    public void SetVersion(string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        Version = version.Trim();
    }

    public void SetTitle(string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        Title = title.Trim();
    }

    public void SetDescription(string? description)
    {
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    }

    public void AddItem(Guid serviceId, string version)
    {
        if (Status is ReleaseStatus.Deployed or ReleaseStatus.RolledBack)
            throw new InvalidOperationException("Cannot change the services of a released or rolled back release.");

        if (serviceId == Guid.Empty)
            throw new ArgumentException("Service id is required.", nameof(serviceId));

        var existing = _items.Find(item => item.ServiceId == serviceId);
        if (existing is not null)
        {
            existing.SetVersion(version);
            return;
        }

        _items.Add(new ReleaseItem(Id, serviceId, version));
    }

    public void RemoveItem(Guid serviceId)
    {
        if (Status is ReleaseStatus.Deployed or ReleaseStatus.RolledBack)
            throw new InvalidOperationException("Cannot change the services of a released or rolled back release.");

        _items.RemoveAll(item => item.ServiceId == serviceId);
    }

    public string? VersionFor(Guid serviceId)
    {
        return _items.Find(item => item.ServiceId == serviceId)?.ServiceVersion;
    }

    public void Plan()
    {
        if (Status != ReleaseStatus.Draft)
            throw new InvalidOperationException("Only draft releases can be planned.");
        Status = ReleaseStatus.Planned;
    }

    public void Start()
    {
        if (Status != ReleaseStatus.Planned)
            throw new InvalidOperationException("Only planned releases can be started.");
        Status = ReleaseStatus.InProgress;
    }

    public void Deploy()
    {
        if (Status != ReleaseStatus.InProgress)
            throw new InvalidOperationException("Only in-progress releases can be deployed.");
        Status = ReleaseStatus.Deployed;
        ReleasedAt = DateTime.UtcNow;
    }

    public void Rollback()
    {
        if (Status is ReleaseStatus.Draft or ReleaseStatus.Cancelled)
            throw new InvalidOperationException("Cannot rollback a draft or cancelled release.");
        Status = ReleaseStatus.RolledBack;
    }

    public void Cancel()
    {
        if (Status is ReleaseStatus.Deployed or ReleaseStatus.RolledBack)
            throw new InvalidOperationException("Cannot cancel a deployed or rolled back release.");
        Status = ReleaseStatus.Cancelled;
    }
}
