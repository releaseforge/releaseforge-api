using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class DeploymentEmailBuilderTests
{
    private static readonly DateTime Scheduled = new(2099, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AuthorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static DeploymentTracker Tracker()
    {
        var tracker = new DeploymentTracker(
            "Checkout release",
            "Ship the cart fix",
            "Production",
            Scheduled,
            Guid.NewGuid(),
            [
                ("lead@example.com", DeploymentRecipientType.To),
                ("audit@example.com", DeploymentRecipientType.Cc)
            ]);

        tracker.Start();

        tracker.AddUpdate(
            1,
            new DateTime(2026, 12, 15, 7, 0, 0, DateTimeKind.Utc),
            "Raj Patel",
            AuthorId,
            DeploymentUpdateAuthorRole.DevOps,
            "checkout-api",
            DeploymentUpdateStatus.InProgress,
            "Deployment started",
            detailsHtml: null,
            notes: null);

        tracker.AddUpdate(
            2,
            new DateTime(2026, 12, 15, 7, 15, 0, DateTimeKind.Utc),
            "Lina Hoffmann",
            Guid.NewGuid(),
            DeploymentUpdateAuthorRole.QA,
            "checkout-api",
            DeploymentUpdateStatus.Verified,
            "Smoke passed",
            "<p>All green <strong>v1.2.3</strong></p>",
            "Ran 12 checks");

        return tracker;
    }

    private static DeploymentTracker TrackerWithOneUpdate()
    {
        var tracker = new DeploymentTracker(
            "Checkout release",
            description: null,
            "Production",
            Scheduled,
            Guid.NewGuid(),
            [("lead@example.com", DeploymentRecipientType.To)]);

        tracker.Start();

        tracker.AddUpdate(
            1,
            DateTime.UtcNow,
            "Raj Patel",
            AuthorId,
            DeploymentUpdateAuthorRole.DevOps,
            component: null,
            DeploymentUpdateStatus.InProgress,
            "Deployment started",
            detailsHtml: null,
            notes: null);

        return tracker;
    }

    [Fact]
    public void TheTableCarriesEveryUpdate_AndTheDetailBlocksAreNumberedToMatchTheRefColumn()
    {
        var tracker = Tracker();

        var content = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 2);

        Assert.Equal("Deployment: Checkout release", content.Subject);
        Assert.Contains("Time (UTC)", content.HtmlBody);
        Assert.Contains("Updated By", content.HtmlBody);
        Assert.Contains("Component", content.HtmlBody);
        Assert.Contains("Status", content.HtmlBody);
        Assert.Contains("Summary", content.HtmlBody);
        Assert.Contains("Raj Patel", content.HtmlBody);
        Assert.Contains("Lina Hoffmann", content.HtmlBody);
        Assert.Contains("Smoke passed", content.HtmlBody);

        // One detail block per update, in the same order as the table.
        Assert.Contains("Update #1", content.HtmlBody);
        Assert.Contains("Update #2", content.HtmlBody);
        Assert.True(
            content.HtmlBody.IndexOf("Update #1", StringComparison.Ordinal) <
            content.HtmlBody.IndexOf("Update #2", StringComparison.Ordinal));
    }

    [Fact]
    public void TheTableIsCappedAtTheAnnouncedUpdate()
    {
        var tracker = Tracker();

        var content = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 1);

        Assert.Contains("Update #1", content.HtmlBody);
        Assert.DoesNotContain("Update #2", content.HtmlBody);
        Assert.DoesNotContain("Smoke passed", content.HtmlBody);
    }

    [Fact]
    public void SummaryNotesAndNames_AreHtmlEscaped()
    {
        var tracker = Tracker();

        tracker.AddUpdate(
            3,
            DateTime.UtcNow,
            "<img src=x onerror=alert(1)>",
            Guid.NewGuid(),
            DeploymentUpdateAuthorRole.Dev,
            component: "<b>api</b>",
            DeploymentUpdateStatus.Issue,
            "Use <script>alert(1)</script> carefully",
            detailsHtml: null,
            notes: "<b>note</b>");

        var content = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 3);
        var html = content.HtmlBody;

        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.Contains("&lt;b&gt;note&lt;/b&gt;", html);
        Assert.Contains("&lt;b&gt;api&lt;/b&gt;", html);
    }

    [Fact]
    public void DetailsHtmlIsSanitizedAgainBeforeItIsEmbedded()
    {
        var tracker = Tracker();
        var builder = new DeploymentEmailBuilder(
            DeploymentEmailSettings.Default,
            new ReleaseForge.Infrastructure.Security.HtmlSanitizerService());

        tracker.AddUpdate(
            3,
            DateTime.UtcNow,
            "Raj Patel",
            Guid.NewGuid(),
            DeploymentUpdateAuthorRole.DevOps,
            component: null,
            DeploymentUpdateStatus.InProgress,
            "Sanitized",
            "<p onclick=\"steal()\">Hello<script>evil()</script></p>",
            notes: null);

        var html = builder.BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 3).HtmlBody;

        Assert.DoesNotContain("onclick", html);
        Assert.DoesNotContain("evil()", html);
        Assert.Contains("Hello", html);
    }

    [Fact]
    public void InlineImages_BecomeAViewImageLink_NotAThumbnail()
    {
        var tracker = Tracker();
        var attachmentId = Guid.Parse("22222222-2222-2222-2222-222222222222");

        tracker.AddUpdate(
            3,
            DateTime.UtcNow,
            "Raj Patel",
            Guid.NewGuid(),
            DeploymentUpdateAuthorRole.DevOps,
            component: null,
            DeploymentUpdateStatus.InProgress,
            "Screenshot attached",
            $"<p>See below</p><img src=\"/api/deployment-tracker/attachments/{attachmentId}/content\" alt=\"capture\">",
            notes: null);

        var html = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 3).HtmlBody;

        Assert.DoesNotContain("<img", html);
        Assert.Contains("View image", html);
        Assert.Contains(
            $"http://localhost:3000/api/deployment-tracker/attachments/{attachmentId}/content",
            html);
    }

    [Fact]
    public void ALargeUpdate_IsCutAtATagBoundary_AndLinked()
    {
        var tracker = Tracker();

        var big = string.Concat(Enumerable.Repeat($"<p>{new string('x', 200)}</p>", 150));

        tracker.AddUpdate(
            3,
            DateTime.UtcNow,
            "Raj Patel",
            Guid.NewGuid(),
            DeploymentUpdateAuthorRole.DevOps,
            component: null,
            DeploymentUpdateStatus.InProgress,
            "Huge log",
            big + "<p>TAIL_MARKER</p>",
            notes: null);

        var html = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 3).HtmlBody;

        Assert.DoesNotContain("TAIL_MARKER", html);
        Assert.Contains("View full update", html);
        Assert.Contains(
            $"http://localhost:3000/deployment-tracker/{tracker.Id}#update-3",
            html);
    }

    [Fact]
    public void AttachmentsAreChipsWithNameSizeDescriptionAndALoginProtectedLink()
    {
        var tracker = Tracker();

        var update = tracker.AddUpdate(
            3,
            DateTime.UtcNow,
            "Raj Patel",
            Guid.NewGuid(),
            DeploymentUpdateAuthorRole.DevOps,
            component: null,
            DeploymentUpdateStatus.InProgress,
            "Log attached",
            detailsHtml: null,
            notes: null);

        var attachment = new DeploymentTrackerAttachment(
            null,
            "pod.log",
            "text/plain",
            2048,
            new string('a', 64),
            "pod output",
            AuthorId);

        update.Attach(attachment);

        var html = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 3).HtmlBody;

        Assert.Contains("pod.log", html);
        Assert.Contains("2 KB", html);
        Assert.Contains("pod output", html);
        Assert.Contains(
            $"http://localhost:3000/api/deployment-tracker/attachments/{attachment.Id}/content",
            html);
        Assert.Contains("require sign-in", html);
    }

    [Fact]
    public void TheFirstMailRootsTheThread_AndLaterMailsReplyToIt()
    {
        var tracker = TrackerWithOneUpdate();
        var builder = TestEmails.Builder();

        var started = builder.QueueThreadMail(tracker, EmailOutboxKind.Started, updateSeq: 1);

        Assert.Null(started.InReplyTo);
        Assert.Null(started.References);
        Assert.Matches(@"^<[0-9a-f]{32}@releaseforge\.local>$", started.MessageId);
        Assert.Equal(started.MessageId, tracker.ThreadRootMessageId);
        Assert.Equal(EmailOutboxKind.Started, started.Kind);
        Assert.Equal(0, started.OrderKey);

        var update = builder.QueueThreadMail(tracker, EmailOutboxKind.Update, updateSeq: 2);

        Assert.Equal(started.MessageId, update.InReplyTo);
        Assert.Equal(started.MessageId, update.References);
        Assert.Equal(started.Subject, update.Subject);
        Assert.Equal(2, update.OrderKey);

        var closed = builder.QueueThreadMail(tracker, EmailOutboxKind.Closed);
        Assert.Equal(started.MessageId, closed.InReplyTo);
        Assert.Equal(int.MaxValue, closed.OrderKey);
    }

    [Fact]
    public void MailOneAndMailThree_ShareTheSameRootHeaders_AndEachHasItsOwnMessageId()
    {
        var tracker = Tracker();
        var builder = TestEmails.Builder();

        var first = builder.QueueThreadMail(tracker, EmailOutboxKind.Started, updateSeq: 1);
        var second = builder.QueueThreadMail(tracker, EmailOutboxKind.Update, updateSeq: 2);
        var third = builder.QueueThreadMail(tracker, EmailOutboxKind.Update, updateSeq: 3);

        // Mail 1 is the root: no reply headers, and its id becomes the thread root.
        Assert.Null(first.InReplyTo);
        Assert.Null(first.References);
        Assert.Equal(first.MessageId, tracker.ThreadRootMessageId);

        // Mail 3 replies to mail 1, not to mail 2.
        Assert.Equal(first.MessageId, third.InReplyTo);
        Assert.Equal(first.MessageId, third.References);
        Assert.Equal(first.MessageId, second.InReplyTo);

        // Every mail has a unique Message-ID and the same subject.
        Assert.Equal(3, new[] { first.MessageId, second.MessageId, third.MessageId }.Distinct().Count());
        Assert.All(new[] { first, second, third }, mail => Assert.Equal("Deployment: Checkout release", mail.Subject));
    }

    [Fact]
    public void CrLfInATrackerName_IsStrippedFromTheThreadSubject()
    {
        var subject = DeploymentEmailBuilder.ThreadSubject("Checkout\r\nBcc: attacker@example.com\nX-Evil: 1");

        Assert.DoesNotContain('\r', subject);
        Assert.DoesNotContain('\n', subject);
        Assert.Equal("Deployment: Checkout Bcc: attacker@example.com X-Evil: 1", subject);
    }

    [Fact]
    public void TheReminder_HasItsOwnSubject_AndIsNotPartOfTheThread()
    {
        var tracker = TrackerWithOneUpdate();

        var reminder = TestEmails.Builder().QueueReminder(tracker);

        Assert.Equal("Upcoming Deployment Notification", reminder.Subject);
        Assert.Null(reminder.InReplyTo);
        Assert.Null(reminder.References);
        Assert.Equal(-1, reminder.OrderKey);
        Assert.Contains("Upcoming deployment", reminder.HtmlBody);
        Assert.Contains("2099-01-01 10:00 UTC", reminder.HtmlBody);
        Assert.Contains($"http://localhost:3000/deployment-tracker/{tracker.Id}", reminder.HtmlBody);
        Assert.Equal(Scheduled.AddMinutes(-10), reminder.NextAttemptAtUtc);
    }

    [Fact]
    public void TheClosingMail_CarriesTheFinalStatusTheDurationAndTheFooter()
    {
        var tracker = Tracker();
        tracker.Close(DeploymentTrackerStatus.Success);

        var html = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Closed).HtmlBody;

        Assert.Contains("Final status", html);
        Assert.Contains("Success", html);
        Assert.Contains("Total duration:", html);
        Assert.Contains("Generated on:", html);
        Assert.Contains(DeploymentEmailSettings.AutomationFooter, html);
        Assert.Contains("max-width:700px", html);
        Assert.DoesNotContain("<script", html);
    }

    [Fact]
    public void TheSubjectStaysConstant_AcrossTheThread()
    {
        var tracker = Tracker();

        var first = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Started, upToSeq: 1);
        var third = TestEmails.Builder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 2);

        Assert.Equal(first.Subject, third.Subject);
        Assert.Equal("Deployment: Checkout release", third.Subject);
    }
}
