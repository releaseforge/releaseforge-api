using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Domain.Entities;

/// <summary>Someone who receives every update mail of a deployment.</summary>
public class DeploymentTrackerRecipient
{
    public const int EmailMaxLength = 320;

    public Guid Id { get; private set; }
    public Guid DeploymentId { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public DeploymentRecipientType Type { get; private set; }

    private DeploymentTrackerRecipient() { }

    internal DeploymentTrackerRecipient(Guid deploymentId, string email, DeploymentRecipientType type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        var trimmed = email.Trim().ToLowerInvariant();
        if (trimmed.Length > EmailMaxLength)
            throw new ArgumentException($"The email cannot exceed {EmailMaxLength} characters.", nameof(email));

        if (!trimmed.Contains('@', StringComparison.Ordinal))
            throw new ArgumentException("The email is not a valid address.", nameof(email));

        Id = Guid.NewGuid();
        DeploymentId = deploymentId;
        Email = trimmed;
        Type = type;
    }
}
