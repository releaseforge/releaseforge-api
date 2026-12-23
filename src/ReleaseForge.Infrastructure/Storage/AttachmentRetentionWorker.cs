using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReleaseForge.Infrastructure.Persistence;

namespace ReleaseForge.Infrastructure.Storage;

/// <summary>
/// Keeps the attachment tables from growing without bound. Two things are removed:
/// the bytes of attachments deleted more than the retention period ago (the metadata row,
/// its hash and who deleted it stay as the audit trail), and uploads the editor made but
/// never saved, which otherwise leak one row per abandoned form.
/// </summary>
internal sealed class AttachmentRetentionWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<AttachmentRetentionWorker> logger) : BackgroundService
{
    /// <summary>Twice a day is enough for both windows.</summary>
    private static readonly TimeSpan Interval = TimeSpan.FromHours(12);

    public const int DeletedContentRetentionDays = 30;

    /// <summary>An inline upload that is not saved within a day is treated as abandoned.</summary>
    public const int UnclaimedUploadLifetimeHours = 24;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        try
        {
            do
            {
                await PurgeAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    private async Task PurgeAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await PurgeDeletedContentAsync(context, cancellationToken);
            await PurgeAbandonedUploadsAsync(context, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // The next tick retries; a failed purge must not stop the host.
            logger.LogError(exception, "Purging deployment tracker attachments failed.");
        }
    }

    private async Task PurgeDeletedContentAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow.AddDays(-DeletedContentRetentionDays);

        var purged = await context.DeploymentTrackerAttachmentContents
            .Where(content => context.DeploymentTrackerAttachments.Any(attachment =>
                attachment.Id == content.AttachmentId &&
                attachment.IsDeleted &&
                attachment.DeletedAt != null &&
                attachment.DeletedAt < cutoff))
            .ExecuteDeleteAsync(cancellationToken);

        if (purged > 0)
            logger.LogInformation(
                "Purged the content of {Count} deleted deployment tracker attachments.", purged);
    }

    private async Task PurgeAbandonedUploadsAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow.AddHours(-UnclaimedUploadLifetimeHours);

        var abandoned = await context.DeploymentTrackerAttachments
            .Where(attachment => attachment.UpdateId == null && attachment.UploadedAt < cutoff)
            .ToListAsync(cancellationToken);

        if (abandoned.Count == 0)
            return;

        // The content row goes with it through the cascading foreign key.
        context.DeploymentTrackerAttachments.RemoveRange(abandoned);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Removed {Count} uploads that were never attached to an update.", abandoned.Count);
    }
}
