using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class EmailOutboxMessageTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 8, 0, 0, DateTimeKind.Utc);

    private static EmailOutboxMessage Message(DateTime? dueAt = null) => new(
        Guid.NewGuid(),
        EmailOutboxKind.Update,
        updateSeq: 1,
        orderKey: 1,
        "lead@example.com",
        "audit@example.com",
        "Deployment: Checkout release",
        "<p>Body</p>",
        $"<{Guid.NewGuid():N}@releaseforge.local>",
        inReplyTo: null,
        references: null,
        Now,
        dueAt);

    [Fact]
    public void NewRows_ArePendingAndDueImmediatelyUnlessAFutureTimeIsGiven()
    {
        var now = Message();
        Assert.Equal(EmailOutboxStatus.Pending, now.Status);
        Assert.Equal(Now, now.NextAttemptAtUtc);

        var later = Message(Now.AddMinutes(30));
        Assert.Equal(Now.AddMinutes(30), later.NextAttemptAtUtc);
    }

    [Fact]
    public void Failures_BackOffOneFiveFifteenSixtyMinutes_ThenParkTheRow()
    {
        var message = Message();
        var expected = new[] { 1, 5, 15, 60 };

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var failedAt = Now.AddMinutes(attempt);

            message.RegisterFailure($"smtp refused ({attempt})", failedAt);

            Assert.Equal(EmailOutboxStatus.Pending, message.Status);
            Assert.Equal(attempt, message.Attempts);
            Assert.Equal(failedAt.AddMinutes(expected[attempt - 1]), message.NextAttemptAtUtc);
            Assert.Contains($"smtp refused ({attempt})", message.LastError);
        }

        message.RegisterFailure("smtp refused (5)", Now.AddHours(5));

        Assert.Equal(EmailOutboxStatus.Failed, message.Status);
        Assert.Equal(5, message.Attempts);
        Assert.Equal("smtp refused (5)", message.LastError);
        Assert.Null(message.SentAt);
    }

    [Fact]
    public void AFailedRow_IsNoLongerPending_SoItDoesNotBlockItsThread()
    {
        var message = Message();

        for (var attempt = 1; attempt <= EmailOutboxMessage.MaxAttempts; attempt++)
            message.RegisterFailure("smtp down", Now.AddHours(attempt));

        Assert.Equal(EmailOutboxStatus.Failed, message.Status);
        Assert.NotEqual(EmailOutboxStatus.Pending, message.Status);
    }

    [Fact]
    public void MarkSent_RecordsTheTimeAndClearsTheLastError()
    {
        var message = Message();
        message.RegisterFailure("temporary", Now);
        message.MarkSent(Now.AddMinutes(2));

        Assert.Equal(EmailOutboxStatus.Sent, message.Status);
        Assert.Equal(Now.AddMinutes(2), message.SentAt);
        Assert.Null(message.LastError);
    }

    [Fact]
    public void RedirectTo_OnlyChangesAPendingRow()
    {
        var message = Message();
        message.RedirectTo("new@example.com", "cc@example.com");

        Assert.Equal("new@example.com", message.ToEmails);
        Assert.Equal("cc@example.com", message.CcEmails);

        message.MarkSent(Now);
        message.RedirectTo("ignored@example.com", null);

        Assert.Equal("new@example.com", message.ToEmails);
    }

    [Fact]
    public void Cancel_ParksAPendingRowWithAReason()
    {
        var message = Message();

        message.Cancel("The deployment started early.", Now);

        Assert.Equal(EmailOutboxStatus.Failed, message.Status);
        Assert.Equal("The deployment started early.", message.LastError);
    }

    [Fact]
    public void ALongError_IsTruncatedToTheColumnSize()
    {
        var message = Message();

        message.RegisterFailure(new string('x', EmailOutboxMessage.LastErrorMaxLength + 50), Now);

        Assert.Equal(EmailOutboxMessage.LastErrorMaxLength, message.LastError!.Length);
    }
}
