using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Domain.Entities;

/// <summary>
/// One deployable unit of a product, e.g. "ironfleet-api". Owns its repository,
/// pipeline and DevOps owner. Deployments are always recorded against a service.
/// </summary>
public class Service
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public ServiceKind Kind { get; private set; }
    public string? Description { get; private set; }
    public string? RepositoryUrl { get; private set; }
    public string? DefaultBranch { get; private set; }
    public string? Path { get; private set; }
    public Guid? DevOpsOwnerId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private readonly List<ServiceMember> _members = [];
    public IReadOnlyCollection<ServiceMember> Members => _members.AsReadOnly();

    private readonly List<Pipeline> _pipelines = [];
    public IReadOnlyCollection<Pipeline> Pipelines => _pipelines.AsReadOnly();

    private Service() { }

    public Service(
        Guid productId,
        string name,
        ServiceKind kind,
        string? description,
        string? repositoryUrl,
        string? defaultBranch,
        string? path,
        Guid? devOpsOwnerId)
    {
        Id = Guid.NewGuid();
        ProductId = productId;
        Kind = kind;
        Description = description;
        RepositoryUrl = repositoryUrl;
        DefaultBranch = defaultBranch;
        Path = path;
        DevOpsOwnerId = devOpsOwnerId;
        CreatedAt = DateTime.UtcNow;
        SetName(name);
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

    public void SetKind(ServiceKind kind)
    {
        Kind = kind;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetDescription(string? description)
    {
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetRepository(string? repositoryUrl, string? defaultBranch, string? path)
    {
        if (!string.IsNullOrWhiteSpace(repositoryUrl))
        {
            if (!Uri.TryCreate(repositoryUrl, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException("Repository URL must be an absolute http or https URL.", nameof(repositoryUrl));
            }
        }

        RepositoryUrl = string.IsNullOrWhiteSpace(repositoryUrl) ? null : repositoryUrl.Trim();
        DefaultBranch = string.IsNullOrWhiteSpace(defaultBranch) ? null : defaultBranch.Trim();
        Path = string.IsNullOrWhiteSpace(path) ? null : path.Trim().Trim('/');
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
            _members.Add(new ServiceMember
            {
                ServiceId = Id,
                UserId = member.UserId,
                Role = string.IsNullOrWhiteSpace(member.Role) ? "Developer" : member.Role.Trim()
            });
        }
        UpdatedAt = DateTime.UtcNow;
    }

    public Pipeline CreatePipeline(string name)
    {
        var pipeline = new Pipeline(Id, name);
        _pipelines.Add(pipeline);
        UpdatedAt = DateTime.UtcNow;
        return pipeline;
    }
}
