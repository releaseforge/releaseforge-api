namespace ReleaseForge.Domain.Entities;

/// <summary>Build and deploy pipeline owned by one service.</summary>
public class Pipeline
{
    public Guid Id { get; private set; }
    public Guid ServiceId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }

    private Pipeline() { }

    public Pipeline(Guid serviceId, string name)
    {
        Id = Guid.NewGuid();
        ServiceId = serviceId;
        SetName(name);
        CreatedAt = DateTime.UtcNow;
    }

    public void SetName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name.Trim();
    }
}
