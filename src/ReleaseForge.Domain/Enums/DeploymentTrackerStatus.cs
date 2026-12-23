namespace ReleaseForge.Domain.Enums;

/// <summary>Lifecycle of a deployment tracker record.</summary>
public enum DeploymentTrackerStatus
{
    Scheduled,
    InProgress,
    Success,
    Failed,
    RolledBack
}
