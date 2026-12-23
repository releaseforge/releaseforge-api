using ReleaseForge.Application.DeploymentTrackers.Commands.CreateDeploymentTracker;
using ReleaseForge.Application.DeploymentTrackers.Emails;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class CreateDeploymentTrackerDefaultsTests
{
    private static CreateDeploymentTrackerCommandHandler Handler(
        FakeTrackerRepository repository,
        FakeEmailOutboxRepository outbox,
        DeploymentEmailDefaults defaults,
        CountingUnitOfWork unitOfWork) =>
        new(repository, outbox, TestEmails.Builder(), defaults, unitOfWork);

    [Fact]
    public async Task WithoutExplicitRecipients_TheConfiguredDefaultsAreCopied_InTheSameSave()
    {
        var repository = new FakeTrackerRepository();
        var outbox = new FakeEmailOutboxRepository();
        var unitOfWork = new CountingUnitOfWork();

        var handler = Handler(
            repository,
            outbox,
            new DeploymentEmailDefaults(["lead@example.com"], ["audit@example.com"]),
            unitOfWork);

        var result = await handler.Handle(
            new CreateDeploymentTrackerCommand(
                "Checkout release",
                Description: null,
                "Production",
                DateTime.UtcNow.AddHours(2),
                Guid.NewGuid(),
                []),
            CancellationToken.None);

        Assert.Equal(2, result.Recipients.Count);
        Assert.Contains(result.Recipients, recipient => recipient.Email == "lead@example.com" && recipient.Type == "To");
        Assert.Contains(result.Recipients, recipient => recipient.Email == "audit@example.com" && recipient.Type == "Cc");

        // The reminder is queued by the same SaveChanges and is not part of the thread.
        var reminder = Assert.Single(outbox.Added);
        Assert.Equal(ReleaseForge.Domain.Enums.EmailOutboxKind.Reminder, reminder.Kind);
        Assert.Null(reminder.InReplyTo);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task WithoutRecipientsAndWithoutDefaults_TheCreateIsRejected()
    {
        var handler = Handler(
            new FakeTrackerRepository(),
            new FakeEmailOutboxRepository(),
            DeploymentEmailDefaults.Empty,
            new CountingUnitOfWork());

        await Assert.ThrowsAsync<ReleaseForge.Application.Common.Exceptions.ValidationException>(() =>
            handler.Handle(
                new CreateDeploymentTrackerCommand(
                    "Checkout release",
                    Description: null,
                    "Production",
                    DateTime.UtcNow.AddHours(2),
                    Guid.NewGuid(),
                    []),
                CancellationToken.None));
    }
}
