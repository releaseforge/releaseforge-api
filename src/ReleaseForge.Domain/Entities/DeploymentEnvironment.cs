using ReleaseForge.Domain.Common;

namespace ReleaseForge.Domain.Entities;

/// <summary>Environment shared by every service of one product.</summary>
public class DeploymentEnvironment
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Slug { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }

    private DeploymentEnvironment() { }

    public DeploymentEnvironment(Guid productId, string name, int sortOrder = 0)
    {
        Id = Guid.NewGuid();
        ProductId = productId;
        SortOrder = sortOrder;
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
    }

    public void SetSortOrder(int sortOrder)
    {
        SortOrder = sortOrder;
    }
}
