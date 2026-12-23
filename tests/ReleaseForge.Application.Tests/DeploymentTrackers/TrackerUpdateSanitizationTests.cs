using ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerUpdate;
using ReleaseForge.Application.DeploymentTrackers.Commands.EditTrackerUpdate;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Security;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class TrackerUpdateSanitizationTests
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
    public async Task AddUpdate_SanitizesDetailsHtmlBeforeItIsStored()
    {
        var tracker = StartedTracker();
        var repository = new FakeTrackerRepository { Tracker = tracker, NextSequence = 2 };
        var sanitizer = new HtmlSanitizerService();
        var handler = new AddTrackerUpdateCommandHandler(
            repository,
            new FakeAttachmentStorage(),
            sanitizer,
            TrackerAttachmentSettings.Default,
            new FakeEmailOutboxRepository(),
            new DeploymentEmailBuilder(DeploymentEmailSettings.Default, sanitizer),
            new CountingUnitOfWork());

        var command = new AddTrackerUpdateCommand(
            tracker.Id,
            Guid.NewGuid(),
            "Raj Patel",
            DeploymentUpdateAuthorRole.DevOps,
            Component: null,
            DeploymentUpdateStatus.InProgress,
            "Details",
            "<p onclick=\"steal()\">Hello<script>evil()</script></p>" +
            "<img src=\"https://example.com/shot.png\" onerror=\"steal()\">" +
            "<img src=\"data:image/png;base64,iVBORw0KGgo=\" alt=\"inline\">",
            Notes: null,
            Attachments: []);

        await handler.Handle(command, CancellationToken.None);

        var saved = Assert.Single(tracker.Updates);
        Assert.NotNull(saved.DetailsHtml);
        Assert.Contains("Hello", saved.DetailsHtml);
        Assert.Contains("<p>", saved.DetailsHtml);
        Assert.Contains("data:image/png;base64,iVBORw0KGgo=", saved.DetailsHtml);
        Assert.DoesNotContain("onclick", saved.DetailsHtml);
        Assert.DoesNotContain("onerror", saved.DetailsHtml);
        Assert.DoesNotContain("evil()", saved.DetailsHtml);
        Assert.DoesNotContain("steal()", saved.DetailsHtml);
    }

    [Fact]
    public async Task EditUpdate_SanitizesDetailsHtmlBeforeItIsStored()
    {
        var tracker = StartedTracker();
        var update = tracker.AddUpdate(
            1,
            DateTime.UtcNow,
            "Lina Hoffmann",
            Guid.NewGuid(),
            DeploymentUpdateAuthorRole.QA,
            component: null,
            DeploymentUpdateStatus.Verified,
            "Smoke passed",
            detailsHtml: "<p>Original</p>",
            notes: null);

        var repository = new FakeTrackerRepository { Tracker = tracker, Update = update };
        var sanitizer = new HtmlSanitizerService();
        var handler = new EditTrackerUpdateCommandHandler(
            repository,
            sanitizer,
            new FakeEmailOutboxRepository(),
            new DeploymentEmailBuilder(DeploymentEmailSettings.Default, sanitizer),
            new CountingUnitOfWork());

        await handler.Handle(
            new EditTrackerUpdateCommand(
                update.Id,
                update.UpdatedByUserId,
                EditorCanEditAny: true,
                "Corrected",
                "<a href=\"javascript:alert(1)\">click</a><img src=x onerror=alert(1)>",
                Notes: null,
                update.RowVersion),
            CancellationToken.None);

        Assert.NotNull(update.DetailsHtml);
        Assert.DoesNotContain("javascript:", update.DetailsHtml);
        Assert.DoesNotContain("onerror", update.DetailsHtml);
        Assert.DoesNotContain("alert(1)", update.DetailsHtml);
        Assert.Contains("click", update.DetailsHtml);
    }
}
