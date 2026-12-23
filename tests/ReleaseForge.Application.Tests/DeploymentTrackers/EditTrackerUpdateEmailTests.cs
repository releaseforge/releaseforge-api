using ReleaseForge.Application.DeploymentTrackers.Commands.EditTrackerUpdate;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class EditTrackerUpdateEmailTests
{
    private static readonly Guid AuthorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static (FakeTrackerRepository Repository, FakeEmailOutboxRepository Outbox, DeploymentTrackerUpdate Update) Arrange()
    {
        var tracker = new DeploymentTracker(
            "Checkout release",
            description: null,
            "Production",
            DateTime.UtcNow.AddMinutes(30),
            Guid.NewGuid(),
            [("qa@example.com", DeploymentRecipientType.To)]);

        tracker.Start();

        var update = tracker.AddUpdate(
            1,
            DateTime.UtcNow,
            "Lina Hoffmann",
            AuthorId,
            DeploymentUpdateAuthorRole.QA,
            component: null,
            DeploymentUpdateStatus.Verified,
            "Smoke passed",
            detailsHtml: null,
            notes: null);

        return (new FakeTrackerRepository { Tracker = tracker, Update = update },
            new FakeEmailOutboxRepository(),
            update);
    }

    [Fact]
    public async Task ByDefault_AnEditSendsNoMail()
    {
        var (repository, outbox, update) = Arrange();

        var handler = new EditTrackerUpdateCommandHandler(
            repository,
            new PassthroughSanitizer(),
            outbox,
            TestEmails.Builder(),
            new CountingUnitOfWork());

        await handler.Handle(
            new EditTrackerUpdateCommand(update.Id, AuthorId, EditorCanEditAny: false, "Corrected", null, "typo", update.RowVersion),
            CancellationToken.None);

        Assert.Empty(outbox.Added);
    }

    [Fact]
    public async Task WithEmailOnEdit_ACorrectedCopyGoesIntoTheSameThread()
    {
        var (repository, outbox, update) = Arrange();

        var builder = TestEmails.Builder(DeploymentEmailSettings.Default with { EmailOnEdit = true });

        var handler = new EditTrackerUpdateCommandHandler(
            repository,
            new PassthroughSanitizer(),
            outbox,
            builder,
            new CountingUnitOfWork());

        await handler.Handle(
            new EditTrackerUpdateCommand(update.Id, AuthorId, EditorCanEditAny: false, "Corrected", null, "typo", update.RowVersion),
            CancellationToken.None);

        var queued = Assert.Single(outbox.Added);
        Assert.Equal(EmailOutboxKind.Update, queued.Kind);
        Assert.Equal(1, queued.UpdateSeq);
        Assert.Contains("Corrected", queued.HtmlBody);
        Assert.Contains("(edited v2)", queued.HtmlBody);
    }
}
