using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

/// <summary>In-memory double for the tracker repository. Only the members a test uses are real.</summary>
internal sealed class FakeTrackerRepository : IDeploymentTrackerRepository
{
    public DeploymentTracker? Tracker { get; set; }
    public DeploymentTrackerUpdate? Update { get; set; }
    public List<DeploymentTrackerAttachment> Attachments { get; } = [];
    public int NextSequence { get; set; } = 1;

    public Task<DeploymentTracker?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(Tracker);

    public Task<DeploymentTracker?> GetDetailAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(Tracker);

    public Task<List<DeploymentTracker>> GetAllAsync(
        DeploymentTrackerStatus? status,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Tracker is null ? [] : new List<DeploymentTracker> { Tracker });

    public Task<Dictionary<Guid, int>> GetUpdateCountsAsync(
        IReadOnlyCollection<Guid> trackerIds,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new Dictionary<Guid, int>());

    public Task<int> GetNextUpdateSequenceAsync(Guid trackerId, CancellationToken cancellationToken = default)
        => Task.FromResult(NextSequence);

    public Task<DeploymentTrackerUpdate?> GetUpdateAsync(
        Guid updateId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Update);

    public Task<List<DeploymentTrackerAttachment>> GetAttachmentsAsync(
        IReadOnlyCollection<Guid> attachmentIds,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Attachments.Where(attachment => attachmentIds.Contains(attachment.Id)).ToList());

    public void Add(DeploymentTracker tracker) => Tracker = tracker;
}

internal sealed class CountingUnitOfWork : IUnitOfWork
{
    public int SaveCount { get; private set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;
        return Task.FromResult(0);
    }
}

/// <summary>Records what was staged and proves nothing is committed by the storage itself.</summary>
internal sealed class FakeAttachmentStorage : IAttachmentStorage
{
    public List<DeploymentTrackerAttachment> Added { get; } = [];

    public DeploymentTrackerAttachment Add(AttachmentUpload upload)
    {
        var attachment = new DeploymentTrackerAttachment(
            upload.UpdateId,
            upload.FileName,
            upload.ContentType,
            upload.Content.LongLength,
            "sha",
            upload.Description,
            upload.UploadedBy);

        Added.Add(attachment);
        return attachment;
    }

    public Task<AttachmentContent?> OpenReadAsync(Guid attachmentId, CancellationToken cancellationToken = default)
        => Task.FromResult<AttachmentContent?>(null);

    public Task SoftDeleteAsync(Guid attachmentId, Guid deletedBy, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

/// <summary>Passes content through; sanitizer rules have their own tests.</summary>
internal sealed class PassthroughSanitizer : IHtmlSanitizer
{
    public string Sanitize(string? html) => html ?? string.Empty;
 }

/// <summary>Captures staged outbox rows; nothing leaves the process.</summary>
internal sealed class FakeEmailOutboxRepository : IEmailOutboxRepository
{
    public List<EmailOutboxMessage> Added { get; } = [];

    public void Add(EmailOutboxMessage message) => Added.Add(message);

    public Task<List<EmailOutboxMessage>> GetPendingForTrackerAsync(
        Guid trackerId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(Added
            .Where(message => message.DeploymentTrackerId == trackerId &&
                              message.Status == EmailOutboxStatus.Pending)
            .ToList());
}

internal static class TestEmails
{
    public static DeploymentEmailBuilder Builder(DeploymentEmailSettings? settings = null) =>
        new(settings ?? DeploymentEmailSettings.Default, new PassthroughSanitizer());
}
