namespace ReleaseForge.Domain.Entities;

/// <summary>One person assigned to a service team with a role.</summary>
public class ServiceMember
{
    public Guid ServiceId { get; set; }
    public Guid UserId { get; set; }
    public string Role { get; set; } = "Developer";
}
