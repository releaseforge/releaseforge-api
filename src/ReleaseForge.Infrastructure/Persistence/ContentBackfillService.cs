using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence;

/// <summary>
/// One-shot startup backfill for rows stored before ingestion hardening: deployment logs and
/// stored AI triage output are re-run through <see cref="SecretRedactor"/> and rich text in
/// request notes and tracker updates (current and historical versions) is re-run through the
/// HTML sanitizer. Work is done in keyset-paginated batches and a marker row records
/// completion, so restarts after completion skip the scan and an interrupted run resumes
/// idempotently.
/// </summary>
public sealed class ContentBackfillService(
    AppDbContext context,
    IHtmlSanitizer sanitizer,
    ILogger<ContentBackfillService> logger)
{
    /// <summary>Rows loaded and saved per batch so startup memory stays bounded.</summary>
    public const int BatchSize = 200;

    public async Task<ContentBackfillResult> RunAsync(CancellationToken cancellationToken = default)
    {
        if (await context.ContentBackfillMarkers
            .AnyAsync(marker => marker.Name == ContentBackfillMarker.StartupContentKey, cancellationToken))
        {
            logger.LogInformation("Content backfill was already completed; skipping.");
            return new ContentBackfillResult(0, 0, 0, 0, 0) { AlreadyCompleted = true };
        }

        var deploymentsRedacted = await ProcessBatchesAsync(
            () => context.Deployments
                .Where(deployment => deployment.LogText != null && deployment.LogText != string.Empty),
            deployment => deployment.RedactStoredLog(),
            deployment => deployment.Id,
            cancellationToken);

        var requestsSanitized = await ProcessBatchesAsync(
            () => context.DeploymentRequests
                .Where(request => request.NotesHtml != string.Empty),
            request => request.ApplySanitizedNotes(sanitizer.Sanitize(request.NotesHtml)),
            request => request.Id,
            cancellationToken);

        var updatesSanitized = await ProcessBatchesAsync(
            () => context.DeploymentTrackerUpdates
                .Where(update => update.DetailsHtml != null && update.DetailsHtml != string.Empty),
            update => update.ApplySanitizedDetails(sanitizer.Sanitize(update.DetailsHtml)),
            update => update.Id,
            cancellationToken);

        var versionsSanitized = await ProcessVersionBatchesAsync(cancellationToken);

        var insightsRedacted = await ProcessBatchesAsync(
            () => context.AiInsights
                .Where(insight => insight.PayloadJson != "{}" || insight.Error != null),
            insight => insight.ApplyRedaction(),
            insight => insight.Id,
            cancellationToken);

        var result = new ContentBackfillResult(
            deploymentsRedacted,
            requestsSanitized,
            updatesSanitized,
            versionsSanitized,
            insightsRedacted);

        context.ChangeTracker.Clear();
        context.ContentBackfillMarkers.Add(
            new ContentBackfillMarker(ContentBackfillMarker.StartupContentKey, DateTime.UtcNow));
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Content backfill updated {Deployments} deployment logs, {Requests} request notes, " +
            "{Updates} tracker updates, {Versions} update versions and redacted {Insights} AI insights.",
            deploymentsRedacted,
            requestsSanitized,
            updatesSanitized,
            versionsSanitized,
            insightsRedacted);

        return result;
    }

    /// <summary>
    /// Walks a table in primary-key order, one bounded batch at a time, saving and clearing
    /// the change tracker after each batch. Only rows whose value actually changed are
    /// written, so re-running an interrupted pass is safe.
    /// </summary>
    private async Task<int> ProcessBatchesAsync<T>(
        Func<IQueryable<T>> source,
        Func<T, bool> process,
        Func<T, Guid> idSelector,
        CancellationToken cancellationToken) where T : class
    {
        var changed = 0;
        var lastId = Guid.Empty;

        while (true)
        {
            var batch = await source()
                .Where(entity => EF.Property<Guid>(entity, "Id") > lastId)
                .OrderBy(entity => EF.Property<Guid>(entity, "Id"))
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (batch.Count == 0)
                break;

            var batchChanged = false;

            foreach (var entity in batch)
            {
                if (!process(entity))
                    continue;

                changed++;
                batchChanged = true;
            }

            if (batchChanged)
                await context.SaveChangesAsync(cancellationToken);

            lastId = idSelector(batch[^1]);
            context.ChangeTracker.Clear();
        }

        return changed;
    }

    private async Task<int> ProcessVersionBatchesAsync(CancellationToken cancellationToken)
    {
        var changed = 0;
        var lastUpdateId = Guid.Empty;
        var lastVersion = 0;

        while (true)
        {
            var batch = await context.DeploymentTrackerUpdateVersions
                .Where(version =>
                    version.DetailsHtmlOld != null &&
                    version.DetailsHtmlOld != string.Empty &&
                    (version.UpdateId > lastUpdateId ||
                     (version.UpdateId == lastUpdateId && version.Version > lastVersion)))
                .OrderBy(version => version.UpdateId)
                .ThenBy(version => version.Version)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (batch.Count == 0)
                break;

            var batchChanged = false;

            foreach (var version in batch)
            {
                if (!version.ApplySanitizedDetails(sanitizer.Sanitize(version.DetailsHtmlOld)))
                    continue;

                changed++;
                batchChanged = true;
            }

            if (batchChanged)
                await context.SaveChangesAsync(cancellationToken);

            lastUpdateId = batch[^1].UpdateId;
            lastVersion = batch[^1].Version;
            context.ChangeTracker.Clear();
        }

        return changed;
    }
}

public sealed record ContentBackfillResult(
    int DeploymentsRedacted,
    int RequestsSanitized,
    int UpdatesSanitized,
    int UpdateVersionsSanitized,
    int AiInsightsRedacted = 0)
{
    /// <summary>True when the one-time marker already existed and no scan was done.</summary>
    public bool AlreadyCompleted { get; init; }

    public int TotalChanged =>
        DeploymentsRedacted + RequestsSanitized + UpdatesSanitized + UpdateVersionsSanitized + AiInsightsRedacted;
}
