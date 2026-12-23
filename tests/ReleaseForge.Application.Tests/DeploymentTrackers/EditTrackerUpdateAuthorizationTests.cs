using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Commands.EditTrackerUpdate;
using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class EditTrackerUpdateAuthorizationTests
{
    private static readonly Guid AuthorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static (FakeTrackerRepository Repository, CountingUnitOfWork UnitOfWork, DeploymentTrackerUpdate Update) Arrange()
    {
        var tracker = new DeploymentTracker(
            "Checkout release",
            description: null,
            "Production",
            DateTime.UtcNow.AddMinutes(5),
            Guid.NewGuid(),
            [("qa@example.com", DeploymentRecipientType.To)]);

        tracker.Start();

        var update = tracker.AddUpdate(
            1,
            DateTime.UtcNow,
            "Lina Hoffmann",
            AuthorId,
            DeploymentUpdateAuthorRole.QA,
            component: "checkout-api",
            DeploymentUpdateStatus.Verified,
            "Smoke passed",
            detailsHtml: null,
            notes: null);

        return (new FakeTrackerRepository { Tracker = tracker, Update = update }, new CountingUnitOfWork(), update);
    }

    [Fact]
    public async Task Author_CanEditOwnUpdate_AndAVersionRowIsWritten()
    {
        var (repository, unitOfWork, update) = Arrange();
        var handler = new EditTrackerUpdateCommandHandler(repository, new PassthroughSanitizer(), new FakeEmailOutboxRepository(), TestEmails.Builder(), unitOfWork);

        var result = await handler.Handle(
            new EditTrackerUpdateCommand(update.Id, AuthorId, EditorCanEditAny: false, "Corrected", null, null, update.RowVersion),
            CancellationToken.None);

        Assert.Equal("Corrected", result.Summary);
        Assert.Equal(2, result.Version);
        Assert.Single(update.Versions);
        Assert.Equal("Smoke passed", update.Versions.Single().SummaryOld);
        Assert.Equal(AuthorId, update.Versions.Single().EditedBy);
    }

    [Fact]
    public async Task AnotherContributor_CannotEditSomebodyElsesUpdate()
    {
        var (repository, unitOfWork, update) = Arrange();
        var handler = new EditTrackerUpdateCommandHandler(repository, new PassthroughSanitizer(), new FakeEmailOutboxRepository(), TestEmails.Builder(), unitOfWork);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(
            new EditTrackerUpdateCommand(update.Id, OtherId, EditorCanEditAny: false, "Hijacked", null, null, update.RowVersion),
            CancellationToken.None));

        Assert.Contains("author", exception.Message);
        Assert.Equal("Smoke passed", update.Summary);
        Assert.Empty(update.Versions);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task DevOpsAndAdmin_CanEditAnyUpdate()
    {
        var (repository, unitOfWork, update) = Arrange();
        var handler = new EditTrackerUpdateCommandHandler(repository, new PassthroughSanitizer(), new FakeEmailOutboxRepository(), TestEmails.Builder(), unitOfWork);

        var result = await handler.Handle(
            new EditTrackerUpdateCommand(update.Id, OtherId, EditorCanEditAny: true, "Edited by DevOps", null, null, update.RowVersion),
            CancellationToken.None);

        Assert.Equal("Edited by DevOps", result.Summary);
        Assert.Equal(OtherId, update.Versions.Single().EditedBy);
    }

    [Fact]
    public async Task Editing_WithAStaleRowVersion_IsAConflictAndChangesNothing()
    {
        var (repository, unitOfWork, update) = Arrange();
        var handler = new EditTrackerUpdateCommandHandler(repository, new PassthroughSanitizer(), new FakeEmailOutboxRepository(), TestEmails.Builder(), unitOfWork);

        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => handler.Handle(
            new EditTrackerUpdateCommand(update.Id, AuthorId, EditorCanEditAny: false, "Stale edit", null, null, update.RowVersion + 1),
            CancellationToken.None));

        Assert.Equal("Smoke passed", update.Summary);
        Assert.Empty(update.Versions);
        Assert.Equal(0, unitOfWork.SaveCount);
    }
}
