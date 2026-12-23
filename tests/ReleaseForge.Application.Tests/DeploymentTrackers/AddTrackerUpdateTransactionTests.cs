using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerUpdate;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class AddTrackerUpdateTransactionTests
{
    private static DeploymentTracker StartedTracker()
    {
        var tracker = new DeploymentTracker(
            "Checkout release",
            description: null,
            "Production",
            DateTime.UtcNow.AddMinutes(5),
            Guid.NewGuid(),
            [("qa@example.com", DeploymentRecipientType.To)]);

        tracker.Start();
        return tracker;
    }

    [Fact]
    public async Task FilesAreStaged_ButTheHandlerCommitsExactlyOnce()
    {
        var tracker = StartedTracker();
        var repository = new FakeTrackerRepository { Tracker = tracker, NextSequence = 2 };
        var storage = new FakeAttachmentStorage();
        var unitOfWork = new CountingUnitOfWork();
        var outbox = new FakeEmailOutboxRepository();

        var handler = new AddTrackerUpdateCommandHandler(
            repository,
            storage,
            new PassthroughSanitizer(),
            TrackerAttachmentSettings.Default,
            outbox,
            TestEmails.Builder(),
            unitOfWork);

        var uploader = Guid.NewGuid();
        var command = new AddTrackerUpdateCommand(
            tracker.Id,
            uploader,
            "Raj Patel",
            DeploymentUpdateAuthorRole.DevOps,
            "checkout-api",
            DeploymentUpdateStatus.InProgress,
            "Restarted pods",
            DetailsHtml: null,
            Notes: null,
            Attachments:
            [
                new TrackerAttachmentInput("pod.log", "text/plain", [1, 2, 3], "pod output"),
                new TrackerAttachmentInput("metrics.csv", "text/csv", [4, 5, 6], null)
            ]);

        await handler.Handle(command, CancellationToken.None);

        // The storage never commits on its own, so the update row and both attachment links
        // land in a single transaction.
        Assert.Equal(1, unitOfWork.SaveCount);
        Assert.Equal(2, storage.Added.Count);

        var saved = Assert.Single(tracker.Updates);
        Assert.Equal(2, saved.Attachments.Count);
        Assert.All(saved.Attachments, attachment => Assert.Equal(saved.Id, attachment.UpdateId));
        Assert.All(saved.Attachments, attachment => Assert.Equal(uploader, attachment.UploadedBy));
        Assert.Equal(2, saved.Seq);

        // The notification is part of the same save, not a follow-up call.
        var queued = Assert.Single(outbox.Added);
        Assert.Equal(ReleaseForge.Domain.Enums.EmailOutboxKind.Update, queued.Kind);
        Assert.Equal(2, queued.UpdateSeq);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task MoreFilesThanTheConfiguredLimit_IsRejectedBeforeAnythingIsStored()
    {
        var tracker = StartedTracker();
        var repository = new FakeTrackerRepository { Tracker = tracker, NextSequence = 2 };
        var storage = new FakeAttachmentStorage();
        var unitOfWork = new CountingUnitOfWork();
        var settings = new TrackerAttachmentSettings(1024, MaxFilesPerUpdate: 1);
        var outbox = new FakeEmailOutboxRepository();

        var handler = new AddTrackerUpdateCommandHandler(
            repository,
            storage,
            new PassthroughSanitizer(),
            settings,
            outbox,
            TestEmails.Builder(),
            unitOfWork);

        var command = new AddTrackerUpdateCommand(
            tracker.Id,
            Guid.NewGuid(),
            "Raj Patel",
            DeploymentUpdateAuthorRole.DevOps,
            null,
            DeploymentUpdateStatus.InProgress,
            "Two files",
            null,
            null,
            [
                new TrackerAttachmentInput("a.log", "text/plain", [1], null),
                new TrackerAttachmentInput("b.log", "text/plain", [2], null)
            ]);

        await Assert.ThrowsAsync<ReleaseForge.Application.Common.Exceptions.ValidationException>(
            () => handler.Handle(command, CancellationToken.None));

        Assert.Empty(storage.Added);
        Assert.Empty(tracker.Updates);
        Assert.Equal(0, unitOfWork.SaveCount);
    }
}
