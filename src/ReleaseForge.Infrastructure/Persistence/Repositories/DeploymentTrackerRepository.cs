using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Infrastructure.Persistence.Repositories;

internal sealed class DeploymentTrackerRepository(AppDbContext context) : IDeploymentTrackerRepository
{
    public async Task<DeploymentTracker?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Commands need the whole table: every mail repeats the updates so far. Attachment
        // metadata is loaded, never the bytes. Split, because two collections are loaded.
        return await context.DeploymentTrackers
            .AsSplitQuery()
            .Include(tracker => tracker.Recipients)
            .Include(tracker => tracker.Updates)
                .ThenInclude(update => update.Attachments)
            .FirstOrDefaultAsync(tracker => tracker.Id == id, cancellationToken);
    }

    public async Task<DeploymentTracker?> GetDetailAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Attachment metadata only. The bytes live in a table with no navigation, so this
        // query cannot load them even by accident. Split, because two collections are loaded.
        return await context.DeploymentTrackers
            .AsNoTracking()
            .AsSplitQuery()
            .Include(tracker => tracker.Recipients)
            .Include(tracker => tracker.Updates)
                .ThenInclude(update => update.Attachments)
            .FirstOrDefaultAsync(tracker => tracker.Id == id, cancellationToken);
    }

    public async Task<List<DeploymentTracker>> GetAllAsync(
        DeploymentTrackerStatus? status,
        CancellationToken cancellationToken = default)
    {
        IQueryable<DeploymentTracker> query = context.DeploymentTrackers
            .AsNoTracking()
            .Include(tracker => tracker.Recipients);

        if (status is { } value)
            query = query.Where(tracker => tracker.Status == value);

        return await query
            .OrderByDescending(tracker => tracker.ScheduledAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<Guid, int>> GetUpdateCountsAsync(
        IReadOnlyCollection<Guid> trackerIds,
        CancellationToken cancellationToken = default)
    {
        if (trackerIds.Count == 0)
            return [];

        var ids = trackerIds.ToList();

        var counts = await context.DeploymentTrackerUpdates
            .Where(update => ids.Contains(update.DeploymentId))
            .GroupBy(update => update.DeploymentId)
            .Select(group => new { DeploymentId = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        return counts.ToDictionary(row => row.DeploymentId, row => row.Count);
    }

    public async Task<int> GetNextUpdateSequenceAsync(
        Guid trackerId,
        CancellationToken cancellationToken = default)
    {
        var highest = await context.DeploymentTrackerUpdates
            .Where(update => update.DeploymentId == trackerId)
            .MaxAsync(update => (int?)update.Seq, cancellationToken);

        return (highest ?? 0) + 1;
    }

    public async Task<DeploymentTrackerUpdate?> GetUpdateAsync(
        Guid updateId,
        CancellationToken cancellationToken = default)
    {
        return await context.DeploymentTrackerUpdates
            .AsSplitQuery()
            .Include(update => update.Attachments)
            .Include(update => update.Versions)
            .FirstOrDefaultAsync(update => update.Id == updateId, cancellationToken);
    }

    public async Task<List<DeploymentTrackerAttachment>> GetAttachmentsAsync(
        IReadOnlyCollection<Guid> attachmentIds,
        CancellationToken cancellationToken = default)
    {
        if (attachmentIds.Count == 0)
            return [];

        var ids = attachmentIds.ToList();

        return await context.DeploymentTrackerAttachments
            .Where(attachment => ids.Contains(attachment.Id))
            .ToListAsync(cancellationToken);
    }

    public void Add(DeploymentTracker tracker)
    {
        context.DeploymentTrackers.Add(tracker);
    }
}
