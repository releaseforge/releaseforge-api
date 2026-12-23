using ReleaseForge.Domain.Common;

namespace ReleaseForge.Domain.Entities;

/// <summary>
/// Business-level system, e.g. "Ironfleet". Owns the team, the shared
/// environments and the releases; its services are the deployable units.
/// </summary>
public class Product
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public Guid? DevOpsOwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private readonly List<Service> _services = [];
    public IReadOnlyCollection<Service> Services => _services.AsReadOnly();

    private readonly List<Release> _releases = [];
    public IReadOnlyCollection<Release> Releases => _releases.AsReadOnly();

    private readonly List<ProductMember> _members = [];
    public IReadOnlyCollection<ProductMember> Members => _members.AsReadOnly();

    private readonly List<DeploymentEnvironment> _environments = [];
    public IReadOnlyCollection<DeploymentEnvironment> Environments => _environments.AsReadOnly();

    private Product() { }

    public Product(string name, string? description, Guid? devOpsOwnerId = null)
    {
        Id = Guid.NewGuid();
        SetName(name);
        Description = description;
        DevOpsOwnerId = devOpsOwnerId;
        CreatedAt = DateTime.UtcNow;
    }

    public void SetName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var slug = SlugFactory.From(name);
        if (slug.Length == 0)
            throw new ArgumentException("Name must contain at least one letter or digit.", nameof(name));

        Name = name.Trim();
        Slug = slug;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetDescription(string? description)
    {
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetDevOpsOwner(Guid? devOpsOwnerId)
    {
        DevOpsOwnerId = devOpsOwnerId;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetMembers(IEnumerable<(Guid UserId, string Role)> members)
    {
        _members.Clear();
        foreach (var member in members
            .Where(member => member.UserId != Guid.Empty)
            .DistinctBy(member => member.UserId))
        {
            _members.Add(new ProductMember
            {
                ProductId = Id,
                UserId = member.UserId,
                Role = string.IsNullOrWhiteSpace(member.Role) ? "Developer" : member.Role.Trim()
            });
        }
        UpdatedAt = DateTime.UtcNow;
    }

    public Service CreateService(
        string name,
        Enums.ServiceKind kind,
        string? description,
        string? repositoryUrl,
        string? defaultBranch,
        string? path,
        Guid? devOpsOwnerId)
    {
        var service = new Service(Id, name, kind, description, repositoryUrl, defaultBranch, path, devOpsOwnerId);
        _services.Add(service);
        UpdatedAt = DateTime.UtcNow;
        return service;
    }

    public Release CreateRelease(string version, string title, string? description)
    {
        var release = new Release(Id, version, title, description);
        _releases.Add(release);
        UpdatedAt = DateTime.UtcNow;
        return release;
    }

    public DeploymentEnvironment CreateEnvironment(string name)
    {
        var environment = new DeploymentEnvironment(Id, name, _environments.Count);
        _environments.Add(environment);
        UpdatedAt = DateTime.UtcNow;
        return environment;
    }
}
