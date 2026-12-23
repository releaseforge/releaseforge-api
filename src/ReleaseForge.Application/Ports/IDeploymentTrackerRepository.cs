using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Ports;

public interface IDeploymentTrackerRepository
{
    /// <summary>Tracked entity with recipients. Use for commands that mutate the tracker.</summary>
    Task<DeploymentTracker?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Read-only tracker with recipients, updates, attachments and version history.</summary>
    Task<DeploymentTracker?> GetDetailAsync(Guid id, CancellationToken cancellationToken = default);

    Task<List<DeploymentTracker>> GetAllAsync(
        DeploymentTrackerStatus? status,
        CancellationToken cancellationToken = default);

    /// <summary>Update counts for a page of trackers, without loading the updates themselves.</summary>
    Task<Dictionary<Guid, int>> GetUpdateCountsAsync(
        IReadOnlyCollection<Guid> trackerIds,
        CancellationToken cancellationToken = default);

    /// <summary>Next sequence for the deployment: 1 when no update exists yet.</summary>
    Task<int> GetNextUpdateSequenceAsync(Guid trackerId, CancellationToken cancellationToken = default);

    /// <summary>Tracked update with its attachments and versions. Use for edits.</summary>
    Task<DeploymentTrackerUpdate?> GetUpdateAsync(Guid updateId, CancellationToken cancellationToken = default);

    /// <summary>Tracked attachments by id, used to link uploads to an update.</summary>
    Task<List<DeploymentTrackerAttachment>> GetAttachmentsAsync(
        IReadOnlyCollection<Guid> attachmentIds,
        CancellationToken cancellationToken = default);

    void Add(DeploymentTracker tracker);
}
