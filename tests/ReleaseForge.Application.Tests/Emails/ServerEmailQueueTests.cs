using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Tests.DeploymentTrackers;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.Emails;

public class ServerEmailQueueTests
{
    private static EmailMessage Email(string kind) => new(
        kind,
        Guid.NewGuid(),
        kind == "team_assignment" ? null : Guid.NewGuid(),
        ["lead@example.com", "approver@example.com"],
        ["watcher@example.com"],
        "Server built subject",
        "<p>Server built body</p>",
        "Server built text");

    [Theory]
    [InlineData("deployment_approval", EmailOutboxKind.DeploymentRequestApproval)]
    [InlineData("deployment_decision", EmailOutboxKind.DeploymentRequestDecision)]
    [InlineData("team_assignment", EmailOutboxKind.TeamAssignment)]
    public void Add_RecordsHistoryAndQueuesAnOutboxRow_ForEveryServerKind(
        string emailKind,
        EmailOutboxKind expectedOutboxKind)
    {
        var history = new RecordingEmailHistory();
        var outbox = new FakeEmailOutboxRepository();
        var queue = new ServerEmailQueue(history, outbox, DeploymentEmailSettings.Default);
        var email = Email(emailKind);

        queue.Add(email);

        Assert.Same(email, Assert.Single(history.Added));

        var queued = Assert.Single(outbox.Added);
        Assert.Equal(expectedOutboxKind, queued.Kind);
        Assert.Null(queued.DeploymentTrackerId);
        Assert.Equal("lead@example.com, approver@example.com", queued.ToEmails);
        Assert.Equal("watcher@example.com", queued.CcEmails);
        Assert.Equal(email.Subject, queued.Subject);
        Assert.Equal(email.Html, queued.HtmlBody);
        Assert.Matches(@"^<[0-9a-f]{32}@releaseforge\.local>$", queued.MessageId);
        Assert.Equal(EmailOutboxStatus.Pending, queued.Status);
    }

    [Fact]
    public void Add_RejectsAnUnknownEmailKind_WithoutAddingAnything()
    {
        var history = new RecordingEmailHistory();
        var outbox = new FakeEmailOutboxRepository();
        var queue = new ServerEmailQueue(history, outbox, DeploymentEmailSettings.Default);

        Assert.Throws<ArgumentException>(() => queue.Add(Email("client_supplied")));

        Assert.Empty(history.Added);
        Assert.Empty(outbox.Added);
    }

    [Fact]
    public void FromEmailMessage_RejectsATrackerKind()
    {
        var email = Email("deployment_approval");

        Assert.Throws<ArgumentException>(() =>
            EmailOutboxMessage.FromEmailMessage(
                email,
                EmailOutboxKind.Update,
                "<id@releaseforge.local>",
                DateTime.UtcNow));
    }

    private sealed class RecordingEmailHistory : IEmailRepository
    {
        public List<EmailMessage> Added { get; } = [];

        public Task<List<EmailMessage>> GetAllAsync(
            Guid? productId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Added.ToList());

        public void Add(EmailMessage email) => Added.Add(email);
    }
}
