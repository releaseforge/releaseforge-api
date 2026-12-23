using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Commands.RescheduleDeploymentTracker;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class RescheduleTrackerReminderTests
{
    private static readonly DateTime OriginalStart = new(2099, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime NewStart = new(2099, 1, 2, 14, 30, 0, DateTimeKind.Utc);

    private static (FakeTrackerRepository Repository, FakeEmailOutboxRepository Outbox, EmailOutboxMessage Reminder) Arrange()
    {
        var tracker = new DeploymentTracker(
            "Checkout release",
            "Ship the cart fix",
            "Production",
            OriginalStart,
            Guid.NewGuid(),
            [("lead@example.com", DeploymentRecipientType.To)]);

        var reminder = TestEmails.Builder().QueueReminder(tracker);

        return (new FakeTrackerRepository { Tracker = tracker },
            new FakeEmailOutboxRepository { Added = { reminder } },
            reminder);
    }

    [Fact]
    public async Task Rescheduling_RecomputesThePendingReminderDueTimeAndContent()
    {
        var (repository, outbox, reminder) = Arrange();
        var originalMessageId = reminder.MessageId;

        var handler = new RescheduleDeploymentTrackerCommandHandler(
            repository, outbox, TestEmails.Builder(), new CountingUnitOfWork());

        var tracker = repository.Tracker!;

        await handler.Handle(
            new RescheduleDeploymentTrackerCommand(tracker.Id, NewStart, tracker.RowVersion),
            CancellationToken.None);

        Assert.Equal(NewStart, repository.Tracker.ScheduledAtUtc);
        Assert.Equal(NewStart.AddMinutes(-10), reminder.NextAttemptAtUtc);
        Assert.Contains("2099-01-02 14:30 UTC", reminder.HtmlBody);
        Assert.DoesNotContain("2099-01-01 10:00 UTC", reminder.HtmlBody);
        Assert.NotEqual(originalMessageId, reminder.MessageId);
        Assert.Equal(EmailOutboxKind.Reminder, reminder.Kind);
        Assert.Equal(EmailOutboxStatus.Pending, reminder.Status);
        Assert.Equal("Upcoming Deployment Notification", reminder.Subject);
    }

    [Fact]
    public async Task Rescheduling_WithAStaleRowVersion_IsAConflictAndChangesNothing()
    {
        var (repository, outbox, reminder) = Arrange();
        var originalDue = reminder.NextAttemptAtUtc;

        var handler = new RescheduleDeploymentTrackerCommandHandler(
            repository, outbox, TestEmails.Builder(), new CountingUnitOfWork());

        var tracker = repository.Tracker!;

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => handler.Handle(
            new RescheduleDeploymentTrackerCommand(tracker.Id, NewStart, tracker.RowVersion + 1),
            CancellationToken.None));

        Assert.Equal(OriginalStart, tracker.ScheduledAtUtc);
        Assert.Equal(originalDue, reminder.NextAttemptAtUtc);
    }

    [Fact]
    public void Rescheduling_IsRejectedOnceTheDeploymentHasStarted()
    {
        var (repository, _, _) = Arrange();
        repository.Tracker!.Start();

        Assert.Throws<InvalidOperationException>(() => repository.Tracker.Reschedule(NewStart));
        Assert.Equal(OriginalStart, repository.Tracker.ScheduledAtUtc);
    }
}
