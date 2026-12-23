namespace ReleaseForge.Domain.Enums;

/// <summary>Status a single tracker update reports for the component it touches.</summary>
public enum DeploymentUpdateStatus
{
    InProgress,
    Done,
    Verified,
    Issue,
    Blocked
}
