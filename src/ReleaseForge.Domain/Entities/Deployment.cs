using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Domain.Entities;

/// <summary>One service version moving to one environment.</summary>
public class Deployment
{
    public Guid Id { get; private set; }
    public Guid ServiceId { get; private set; }
    public Guid? ReleaseId { get; private set; }

    /// <summary>The request that queued this deployment, null for ad-hoc deployments.</summary>
    public Guid? DeploymentRequestId { get; private set; }

    public Guid EnvironmentId { get; private set; }
    public string Version { get; private set; } = string.Empty;
    public DeploymentStatus Status { get; private set; }

    /// <summary>Captured pipeline output of the run. Used by the failure triage.</summary>
    public string? LogText { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? StartedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c> concurrency token.</summary>
    public uint RowVersion { get; private set; }

    private Deployment() { }

    public Deployment(
        Guid serviceId,
        Guid? releaseId,
        Guid environmentId,
        string version,
        Guid? deploymentRequestId = null)
    {
        if (serviceId == Guid.Empty)
            throw new ArgumentException("Service id is required.", nameof(serviceId));

        if (environmentId == Guid.Empty)
            throw new ArgumentException("Environment id is required.", nameof(environmentId));

        ArgumentException.ThrowIfNullOrWhiteSpace(version);

        Id = Guid.NewGuid();
        ServiceId = serviceId;
        ReleaseId = releaseId == Guid.Empty ? null : releaseId;
        DeploymentRequestId = deploymentRequestId == Guid.Empty ? null : deploymentRequestId;
        EnvironmentId = environmentId;
        Version = version.Trim();
        Status = DeploymentStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    public void Start()
    {
        if (Status != DeploymentStatus.Pending)
            throw new InvalidOperationException("Only pending deployments can be started.");
        Status = DeploymentStatus.InProgress;
        StartedAt = DateTime.UtcNow;
    }

    public void Succeed()
    {
        if (Status != DeploymentStatus.InProgress)
            throw new InvalidOperationException("Only in-progress deployments can succeed.");
        Status = DeploymentStatus.Succeeded;
        CompletedAt = DateTime.UtcNow;
    }

    public void Fail()
    {
        if (Status != DeploymentStatus.InProgress)
            throw new InvalidOperationException("Only in-progress deployments can fail.");
        Status = DeploymentStatus.Failed;
        CompletedAt = DateTime.UtcNow;
    }

    public void Cancel()
    {
        if (Status is DeploymentStatus.Succeeded or DeploymentStatus.Failed)
            throw new InvalidOperationException("Cannot cancel a completed deployment.");
        Status = DeploymentStatus.Cancelled;
        CompletedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Stores pipeline output for failure triage. Secrets are masked here, at ingestion, so
    /// the stored log never contains credentials even before it is read by any consumer.
    /// </summary>
    public void SetLog(string? logText)
    {
        LogText = string.IsNullOrWhiteSpace(logText)
            ? null
            : SecretRedactor.Redact(logText);
    }

    /// <summary>
    /// Re-applies the secret rules to a log stored before they existed. Returns false when
    /// the stored log is already clean, so an idempotent backfill writes nothing.
    /// </summary>
    public bool RedactStoredLog()
    {
        if (string.IsNullOrEmpty(LogText))
            return false;

        var redacted = SecretRedactor.Redact(LogText);
        if (string.Equals(redacted, LogText, StringComparison.Ordinal))
            return false;

        LogText = redacted;
        return true;
    }

    public void Rollback()
    {
        if (Status != DeploymentStatus.Succeeded)
            throw new InvalidOperationException("Only succeeded deployments can be rolled back.");
        Status = DeploymentStatus.RolledBack;
        CompletedAt = DateTime.UtcNow;
    }
}
