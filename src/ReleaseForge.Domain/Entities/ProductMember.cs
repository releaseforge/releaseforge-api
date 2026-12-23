namespace ReleaseForge.Domain.Entities;

/// <summary>One person assigned to a product team with a role.</summary>
public class ProductMember
{
    public Guid ProductId { get; set; }
    public Guid UserId { get; set; }
    public string Role { get; set; } = "Developer";
}
