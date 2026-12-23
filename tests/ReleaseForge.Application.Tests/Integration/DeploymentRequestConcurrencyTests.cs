using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReleaseForge.Application.DeploymentRequests.Commands.DecideDeploymentRequest;
using ReleaseForge.Application.DeploymentRequests.Dto;
using ReleaseForge.Application.DeploymentRequests.Emails;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Email;
using ReleaseForge.Infrastructure.Persistence;
using ReleaseForge.Infrastructure.Persistence.Repositories;
using ReleaseForge.Infrastructure.Security;

namespace ReleaseForge.Application.Tests.Integration;

[Collection(PostgresCollection.Name)]
public class DeploymentRequestConcurrencyTests(PostgresFixture fixture)
{
    [Fact]
    public async Task TwoConcurrentApprovals_OnlyOneSucceeds_AndOneDeploymentPerServiceIsQueued()
    {
        var approverId = Guid.NewGuid();
        var requesterId = Guid.NewGuid();
        var product = new Product($"Checkout {Guid.NewGuid():N}", null);
        var environment = product.CreateEnvironment("Production");
        var api = product.CreateService(
            "checkout-api", ServiceKind.Api, null, null, null, null, null);
        var worker = product.CreateService(
            "checkout-worker", ServiceKind.Worker, null, null, null, null, null);
        var release = product.CreateRelease("2.0.1", "Cart fix", null);
        release.AddItem(api.Id, "2.0.1");
        release.AddItem(worker.Id, "2.0.1");

        var request = new DeploymentRequest(
            product.Id,
            release.Id,
            environment.Id,
            [api.Id, worker.Id],
            "Application",
            [],
            [],
            [],
            "<p>Deploy the cart fix</p>",
            null,
            [approverId],
            [],
            requesterId,
            null);

        await using (var seed = new AppDbContext(fixture.Options))
        {
            seed.Products.Add(product);
            seed.DeploymentRequests.Add(request);
            await seed.SaveChangesAsync();
        }

        // Both handlers must read the row while it is still PendingApproval, otherwise the
        // second one could simply see the already-decided status instead of racing the write.
        var readBarrier = new ReadBarrier(2);

        await using var contextOne = new AppDbContext(fixture.Options);
        await using var contextTwo = new AppDbContext(fixture.Options);

        var handlerOne = HandlerFor(contextOne, readBarrier, approverId);
        var handlerTwo = HandlerFor(contextTwo, readBarrier, approverId);

        var command = new DecideDeploymentRequestCommand(
            request.Id,
            "Approved",
            approverId,
            "Looks good");

        var tasks = new[]
        {
            Task.Run(() => AttemptAsync(handlerOne, command)),
            Task.Run(() => AttemptAsync(handlerTwo, command))
        };

        var outcomes = await Task.WhenAll(tasks);

        Assert.Equal(1, outcomes.Count(outcome => outcome.Result is not null));
        Assert.Equal(1, outcomes.Count(outcome => outcome.Error is not null));

        var winner = Assert.Single(outcomes, outcome => outcome.Result is not null);
        var loser = Assert.Single(outcomes, outcome => outcome.Error is not null);

        Assert.Equal("Approved", winner.Result!.Status);
        Assert.Equal(approverId, winner.Result.DecidedById);
        Assert.True(IsConflict(loser.Error!), $"Expected a 409-mapped conflict, got {loser.Error}.");

        await using var verify = new AppDbContext(fixture.Options);
        var stored = await verify.DeploymentRequests.SingleAsync(row => row.Id == request.Id);
        Assert.Equal("Approved", stored.Status);
        Assert.Equal(approverId, stored.DecidedById);

        var deployments = await verify.Deployments
            .Where(deployment => deployment.DeploymentRequestId == request.Id)
            .ToListAsync();

        Assert.Equal(2, deployments.Count);
        Assert.Equal(
            new[] { api.Id, worker.Id }.OrderBy(id => id),
            deployments.Select(deployment => deployment.ServiceId).OrderBy(id => id));
        Assert.All(deployments, deployment => Assert.Equal("2.0.1", deployment.Version));
    }

    private DecideDeploymentRequestCommandHandler HandlerFor(AppDbContext context, ReadBarrier barrier, Guid approverId)
    {
        var sanitizer = new HtmlSanitizerService();

        return new DecideDeploymentRequestCommandHandler(
            new BarrierDeploymentRequestRepository(
                new DeploymentRequestRepository(context),
                barrier),
            new ReleaseRepository(context),
            new DeploymentRepository(context),
            new ProductRepository(context),
            new EnvironmentRepository(context),
            new ServerEmailQueue(new EmailRepository(context), new EmailOutboxRepository(context), DeploymentEmailSettings.Default),
            new SingleActiveUserDirectory(new DirectoryUser(approverId, "Approver", "approver@example.com", "Developer")),
            new DeploymentRequestEmailBuilder(DeploymentEmailSettings.Default, sanitizer),
            new UnitOfWork(context));
    }

    private sealed class SingleActiveUserDirectory(DirectoryUser user) : IUserDirectory
    {
        public Task<IReadOnlyList<DirectoryUser>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DirectoryUser>>([user]);
    }

    private static async Task<Attempt> AttemptAsync(
        DecideDeploymentRequestCommandHandler handler,
        DecideDeploymentRequestCommand command)
    {
        try
        {
            var result = await handler.Handle(command, CancellationToken.None);
            return new Attempt(result, null);
        }
        catch (Exception exception)
        {
            return new Attempt(null, exception);
        }
    }

    /// <summary>
    /// Mirrors the API middleware: these exception shapes are what it returns as HTTP 409.
    /// </summary>
    private static bool IsConflict(Exception exception) =>
        exception is DbUpdateConcurrencyException or InvalidOperationException ||
        (exception is DbUpdateException
         {
             InnerException: PostgresException
             {
                 SqlState: PostgresErrorCodes.UniqueViolation
             }
         });

    private sealed record Attempt(DeploymentRequestDto? Result, Exception? Error);

    private sealed class ReadBarrier(int parties)
    {
        private readonly TaskCompletionSource _released =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrived;

        public async Task WaitAsync()
        {
            if (Interlocked.Increment(ref _arrived) == parties)
                _released.TrySetResult();

            await _released.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
    }

    private sealed class BarrierDeploymentRequestRepository(
        IDeploymentRequestRepository inner,
        ReadBarrier barrier) : IDeploymentRequestRepository
    {
        public async Task<DeploymentRequest?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
        {
            var request = await inner.GetByIdAsync(id, cancellationToken);
            await barrier.WaitAsync();
            return request;
        }

        public Task<List<DeploymentRequest>> GetByProductIdAsync(
            Guid productId,
            Guid? releaseId = null,
            CancellationToken cancellationToken = default) =>
            inner.GetByProductIdAsync(productId, releaseId, cancellationToken);

        public Task<List<DeploymentRequest>> GetAllAsync(
            Guid? productId = null,
            CancellationToken cancellationToken = default) =>
            inner.GetAllAsync(productId, cancellationToken);

        public void Add(DeploymentRequest request) => inner.Add(request);

        public void Update(DeploymentRequest request) => inner.Update(request);
    }
}
