using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class EmailOutboxOrderingTests
{
    private static readonly Guid TrackerId = Guid.NewGuid();
    private static readonly DateTime Now = new(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);

    private static PendingEmailRow Row(int orderKey, EmailOutboxKind kind, DateTime dueAt) =>
        new(Guid.NewGuid(), TrackerId, kind, orderKey, dueAt);

    [Fact]
    public void ALaterUpdate_NeverOvertakesAnEarlierPendingOne()
    {
        var seqTwo = Row(2, EmailOutboxKind.Update, Now.AddMinutes(-10));
        var seqOne = Row(1, EmailOutboxKind.Update, Now.AddMinutes(-1));

        var sendable = EmailOutboxOrdering.SelectSendable([seqTwo, seqOne], Now);

        var only = Assert.Single(sendable);
        Assert.Equal(1, only.OrderKey);
    }

    [Fact]
    public void TheClosingMail_WaitsForEveryUpdate()
    {
        var closed = Row(int.MaxValue, EmailOutboxKind.Closed, Now.AddMinutes(-20));
        var update = Row(3, EmailOutboxKind.Update, Now.AddMinutes(-1));

        var sendable = EmailOutboxOrdering.SelectSendable([closed, update], Now);

        Assert.Equal(3, Assert.Single(sendable).OrderKey);
    }

    [Fact]
    public void AReminder_IsNotHeldBackByTheThread()
    {
        var reminder = Row(-1, EmailOutboxKind.Reminder, Now.AddMinutes(-1));
        var started = Row(0, EmailOutboxKind.Started, Now.AddMinutes(-1));

        var sendable = EmailOutboxOrdering.SelectSendable([reminder, started], Now);

        Assert.Equal(2, sendable.Count);
        Assert.Contains(sendable, row => row.Kind == EmailOutboxKind.Reminder);
        Assert.Contains(sendable, row => row.Kind == EmailOutboxKind.Started);
    }

    [Fact]
    public void AnEarlierUpdateInBackoff_BlocksTheLaterUpdate()
    {
        // Update 1 failed once and is waiting for its next attempt; update 2 is due now.
        var seqOneInBackoff = Row(1, EmailOutboxKind.Update, Now.AddMinutes(4));
        var seqTwoDue = Row(2, EmailOutboxKind.Update, Now.AddMinutes(-5));

        var sendable = EmailOutboxOrdering.SelectSendable([seqTwoDue, seqOneInBackoff], Now);

        Assert.Empty(sendable);
    }

    [Fact]
    public void AnEarlierStartedMailInBackoff_BlocksTheFirstUpdate()
    {
        var startedInBackoff = Row(0, EmailOutboxKind.Started, Now.AddMinutes(4));
        var updateDue = Row(1, EmailOutboxKind.Update, Now.AddMinutes(-5));

        var sendable = EmailOutboxOrdering.SelectSendable([updateDue, startedInBackoff], Now);

        Assert.Empty(sendable);
    }

    [Fact]
    public void BackoffOfOneTracker_DoesNotBlockAnotherTracker()
    {
        var otherTracker = new PendingEmailRow(
            Guid.NewGuid(), Guid.NewGuid(), EmailOutboxKind.Update, 1, Now.AddMinutes(-1));

        var sendable = EmailOutboxOrdering.SelectSendable(
            [Row(1, EmailOutboxKind.Update, Now.AddMinutes(4)), otherTracker],
            Now);

        Assert.Equal(otherTracker.Id, Assert.Single(sendable).Id);
    }

    [Fact]
    public void AfterAHeadRowReachesFailed_TheNextRowInTheThreadIsSelected()
    {
        // The worker only ranks Pending rows, so a Failed head row is not in the candidates
        // and the next Pending update becomes the head of its thread.
        var seqTwoDue = Row(2, EmailOutboxKind.Update, Now.AddMinutes(-1));

        var sendable = EmailOutboxOrdering.SelectSendable([seqTwoDue], Now);

        Assert.Equal(seqTwoDue.Id, Assert.Single(sendable).Id);
    }

    [Fact]
    public void AfterAHeadRowReachesFailed_AReminderAndTheNextUpdate_AreStillSelected()
    {
        var reminder = new PendingEmailRow(
            Guid.NewGuid(), TrackerId, EmailOutboxKind.Reminder, -1, Now.AddMinutes(-1));
        var seqTwoDue = Row(2, EmailOutboxKind.Update, Now.AddMinutes(-1));

        var sendable = EmailOutboxOrdering.SelectSendable([reminder, seqTwoDue], Now);

        Assert.Equal(2, sendable.Count);
    }

    [Fact]
    public void RowsThatAreNotDue_AreNotSelected()
    {
        var future = Row(1, EmailOutboxKind.Update, Now.AddMinutes(5));

        Assert.Empty(EmailOutboxOrdering.SelectSendable([future], Now));
    }

    [Fact]
    public void ServerNotifications_AreIndependentOfABackloggedTrackerThread()
    {
        var blockedUpdate = Row(1, EmailOutboxKind.Update, Now.AddMinutes(4));
        var approval = new PendingEmailRow(
            Guid.NewGuid(), null, EmailOutboxKind.DeploymentRequestApproval, 0, Now.AddMinutes(-1));
        var team = new PendingEmailRow(
            Guid.NewGuid(), null, EmailOutboxKind.TeamAssignment, 0, Now.AddMinutes(-1));

        var sendable = EmailOutboxOrdering.SelectSendable([blockedUpdate, approval, team], Now);

        Assert.Equal(2, sendable.Count);
        Assert.Contains(sendable, row => row.Id == approval.Id);
        Assert.Contains(sendable, row => row.Id == team.Id);
    }

    [Fact]
    public void AFutureServerNotification_IsNotSelectedYet()
    {
        var future = new PendingEmailRow(
            Guid.NewGuid(), null, EmailOutboxKind.DeploymentRequestDecision, 0, Now.AddMinutes(5));

        Assert.Empty(EmailOutboxOrdering.SelectSendable([future], Now));
    }

    [Fact]
    public void TrackersAreOrderedIndependently()
    {
        var otherTracker = new PendingEmailRow(
            Guid.NewGuid(), Guid.NewGuid(), EmailOutboxKind.Update, 9, Now.AddMinutes(-1));

        var sendable = EmailOutboxOrdering.SelectSendable(
            [Row(1, EmailOutboxKind.Update, Now.AddMinutes(-1)), otherTracker],
            Now);

        Assert.Equal(2, sendable.Count);
    }
}
