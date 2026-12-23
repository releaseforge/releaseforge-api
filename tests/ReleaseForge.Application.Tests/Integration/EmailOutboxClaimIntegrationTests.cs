using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Email;
using ReleaseForge.Infrastructure.Persistence;

namespace ReleaseForge.Application.Tests.Integration;

[Collection(PostgresCollection.Name)]
public class EmailOutboxClaimIntegrationTests(PostgresFixture fixture)
{
    [Fact]
    public async Task HeadInBackoff_BlocksTheNextUpdateInTheThread()
    {
        var now = DateTime.UtcNow;
        var trackerId = Guid.NewGuid();
        var head = Message(trackerId, EmailOutboxKind.Update, updateSeq: 1, orderKey: 1, dueAt: now.AddMinutes(5));
        var next = Message(trackerId, EmailOutboxKind.Update, updateSeq: 2, orderKey: 2, dueAt: now.AddMinutes(-1));
        await ResetAndSeedAsync(head, next);

        await using var context = new AppDbContext(fixture.Options);
        var candidates = await EmailOutboxWorker.LoadCandidatesAsync(context, now, CancellationToken.None);
        Assert.DoesNotContain(candidates, row => row.Id == next.Id);
        Assert.DoesNotContain(candidates, row => row.Id == head.Id);

        await using var transaction = await context.Database.BeginTransactionAsync();
        Assert.False(await EmailOutboxWorker.TryLockAsync(
            context, transaction, next.Id, now, CancellationToken.None));
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task TwoWorkers_NeverClaimTheSameRow_AndSkipLockedLetsTheSecondClaimAnother()
    {
        var now = DateTime.UtcNow;
        var firstTracker = Guid.NewGuid();
        var secondTracker = Guid.NewGuid();
        var first = Message(firstTracker, EmailOutboxKind.Update, updateSeq: 1, orderKey: 1, dueAt: now.AddMinutes(-1));
        var second = Message(secondTracker, EmailOutboxKind.Update, updateSeq: 1, orderKey: 1, dueAt: now.AddMinutes(-1));
        await ResetAndSeedAsync(first, second);

        await using var workerA = new AppDbContext(fixture.Options);
        await using var workerB = new AppDbContext(fixture.Options);

        await using var transactionA = await workerA.Database.BeginTransactionAsync();
        await using var transactionB = await workerB.Database.BeginTransactionAsync();

        Assert.True(await EmailOutboxWorker.TryLockAsync(
            workerA, transactionA, first.Id, now, CancellationToken.None));

        // Worker B must not wait for A's lock and must not get the same row.
        Assert.False(await EmailOutboxWorker.TryLockAsync(
            workerB, transactionB, first.Id, now, CancellationToken.None));

        // SKIP LOCKED only skips the locked row; another due row is still claimable.
        Assert.True(await EmailOutboxWorker.TryLockAsync(
            workerB, transactionB, second.Id, now, CancellationToken.None));

        await transactionB.RollbackAsync();
        await transactionA.RollbackAsync();
    }

    [Fact]
    public async Task FailedHead_ReleasesTheNextUpdateInTheThread()
    {
        var now = DateTime.UtcNow;
        var trackerId = Guid.NewGuid();
        var failedHead = Message(trackerId, EmailOutboxKind.Update, updateSeq: 1, orderKey: 1, dueAt: now.AddMinutes(-5));
        failedHead.Cancel("Permanently rejected.", now);
        var next = Message(trackerId, EmailOutboxKind.Update, updateSeq: 2, orderKey: 2, dueAt: now.AddMinutes(-1));
        await ResetAndSeedAsync(failedHead, next);

        await using var context = new AppDbContext(fixture.Options);
        var candidates = await EmailOutboxWorker.LoadCandidatesAsync(context, now, CancellationToken.None);

        var candidate = Assert.Single(candidates);
        Assert.Equal(next.Id, candidate.Id);

        await using var transaction = await context.Database.BeginTransactionAsync();
        Assert.True(await EmailOutboxWorker.TryLockAsync(
            context, transaction, next.Id, now, CancellationToken.None));
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Reminder_IsIndependentOfABackloggedUpdateThread()
    {
        var now = DateTime.UtcNow;
        var trackerId = Guid.NewGuid();
        var headInBackoff = Message(trackerId, EmailOutboxKind.Update, updateSeq: 1, orderKey: 1, dueAt: now.AddMinutes(5));
        var reminder = Message(trackerId, EmailOutboxKind.Reminder, updateSeq: null, orderKey: -1, dueAt: now.AddMinutes(-1));
        await ResetAndSeedAsync(headInBackoff, reminder);

        await using var context = new AppDbContext(fixture.Options);
        var candidates = await EmailOutboxWorker.LoadCandidatesAsync(context, now, CancellationToken.None);

        var candidate = Assert.Single(candidates);
        Assert.Equal(reminder.Id, candidate.Id);

        await using var transaction = await context.Database.BeginTransactionAsync();
        Assert.True(await EmailOutboxWorker.TryLockAsync(
            context, transaction, reminder.Id, now, CancellationToken.None));
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task WhenBothAreDue_ReminderAndThreadHeadAreCandidates_ButNotTheBlockedLaterUpdate()
    {
        var now = DateTime.UtcNow;
        var trackerId = Guid.NewGuid();
        var head = Message(trackerId, EmailOutboxKind.Update, updateSeq: 1, orderKey: 1, dueAt: now.AddMinutes(-2));
        var later = Message(trackerId, EmailOutboxKind.Update, updateSeq: 2, orderKey: 2, dueAt: now.AddMinutes(-2));
        var reminder = Message(trackerId, EmailOutboxKind.Reminder, updateSeq: null, orderKey: -1, dueAt: now.AddMinutes(-1));
        await ResetAndSeedAsync(head, later, reminder);

        await using var context = new AppDbContext(fixture.Options);
        var candidates = await EmailOutboxWorker.LoadCandidatesAsync(context, now, CancellationToken.None);
        var candidateIds = candidates.Select(row => row.Id).ToList();

        Assert.Contains(head.Id, candidateIds);
        Assert.Contains(reminder.Id, candidateIds);
        Assert.DoesNotContain(later.Id, candidateIds);
    }

    [Fact]
    public async Task ServerNotification_IsClaimableEvenWhenATrackerThreadIsBlocked()
    {
        var now = DateTime.UtcNow;
        var trackerId = Guid.NewGuid();
        var headInBackoff = Message(trackerId, EmailOutboxKind.Update, updateSeq: 1, orderKey: 1, dueAt: now.AddMinutes(5));
        var notification = new EmailOutboxMessage(
            deploymentTrackerId: null,
            EmailOutboxKind.DeploymentRequestApproval,
            updateSeq: null,
            orderKey: 0,
            "approver@example.com",
            string.Empty,
            "Approval needed: Checkout",
            "<p>Approve</p>",
            $"<{Guid.NewGuid():N}@releaseforge.test>",
            null,
            null,
            DateTime.UtcNow.AddHours(-2),
            now.AddMinutes(-1));
        await ResetAndSeedAsync(headInBackoff, notification);

        await using var context = new AppDbContext(fixture.Options);
        var candidates = await EmailOutboxWorker.LoadCandidatesAsync(context, now, CancellationToken.None);

        var candidate = Assert.Single(candidates);
        Assert.Equal(notification.Id, candidate.Id);
        Assert.Null(candidate.DeploymentTrackerId);

        await using var transaction = await context.Database.BeginTransactionAsync();
        Assert.True(await EmailOutboxWorker.TryLockAsync(
            context, transaction, notification.Id, now, CancellationToken.None));
        await transaction.RollbackAsync();
    }

    private async Task ResetAndSeedAsync(params EmailOutboxMessage[] messages)
    {
        await using var context = new AppDbContext(fixture.Options);
        await context.Database.ExecuteSqlRawAsync("TRUNCATE TABLE email_outbox");
        context.EmailOutbox.AddRange(messages);
        await context.SaveChangesAsync();
    }

    private static EmailOutboxMessage Message(
        Guid trackerId,
        EmailOutboxKind kind,
        int? updateSeq,
        int orderKey,
        DateTime dueAt) =>
        new(
            trackerId,
            kind,
            updateSeq,
            orderKey,
            "recipient@example.com",
            string.Empty,
            $"Deployment update {updateSeq?.ToString() ?? kind.ToString()}",
            "<p>Update body</p>",
            $"<{Guid.NewGuid():N}@releaseforge.test>",
            null,
            null,
            DateTime.UtcNow.AddHours(-2),
            dueAt);
}
