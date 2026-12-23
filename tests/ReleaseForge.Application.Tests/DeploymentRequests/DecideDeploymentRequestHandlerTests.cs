using ReleaseForge.Application.DeploymentRequests.Commands.DecideDeploymentRequest;
using ReleaseForge.Application.DeploymentRequests.Emails;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Tests.DeploymentTrackers;
using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Security;

namespace ReleaseForge.Application.Tests.DeploymentRequests;

public class DecideDeploymentRequestHandlerTests
{
    private static readonly Guid RequesterId = Guid.NewGuid();
    private static readonly Guid ApproverId = Guid.NewGuid();
    private static readonly Guid AdminId = Guid.NewGuid();

    private sealed record ArrangeResult(
        DecideDeploymentRequestCommandHandler Handler,
        DeploymentRequest Request,
        FakeDeploymentRequests Requests,
        List<Deployment> Deployments,
        List<EmailMessage> History,
        FakeEmailOutboxRepository Outbox,
        RecordingUnitOfWork UnitOfWork);

    private static ArrangeResult Arrange(DirectoryUser[] users, Guid? requestedById = null)
    {
        var product = new Product("Checkout", null);
        var environment = product.CreateEnvironment("Production");
        var service = product.CreateService(
            "checkout-api",
            ServiceKind.Api,
            description: null,
            repositoryUrl: null,
            defaultBranch: null,
            path: null,
            devOpsOwnerId: null);
        var release = product.CreateRelease("2.0.1", "Cart fix", null);
        release.AddItem(service.Id, "2.0.1");

        var request = new DeploymentRequest(
            product.Id,
            release.Id,
            environment.Id,
            [service.Id],
            "Application",
            ["API"],
            [],
            [],
            "<p>Deploy it</p>",
            null,
            [ApproverId],
            [],
            requestedById ?? RequesterId,
            null);

        var requests = new FakeDeploymentRequests(request);
        var deployments = new List<Deployment>();
        var history = new List<EmailMessage>();
        var outbox = new FakeEmailOutboxRepository();
        var unitOfWork = new RecordingUnitOfWork();
        var sanitizer = new HtmlSanitizerService();

        var handler = new DecideDeploymentRequestCommandHandler(
            requests,
            new SingleReleaseRepository(release),
            new RecordingDeploymentRepository(deployments),
            new SingleProductRepository(product),
            new EnvironmentRepository(product),
            new ServerEmailQueue(new RecordingEmailHistory(history), outbox, DeploymentEmailSettings.Default),
            new FakeUserDirectory(users),
            new DeploymentRequestEmailBuilder(DeploymentEmailSettings.Default, sanitizer),
            unitOfWork);

        return new ArrangeResult(handler, request, requests, deployments, history, outbox, unitOfWork);
    }

    private static DirectoryUser Requester(string roles = "Developer") =>
        new(RequesterId, "Requester", "requester@example.com", roles);

    private static DirectoryUser Approver(string roles = "Developer") =>
        new(ApproverId, "Approver", "approver@example.com", roles);

    private static DirectoryUser Admin(string roles = "Admin") =>
        new(AdminId, "Admin", "admin@example.com", roles);

    [Theory]
    [InlineData("Viewer")]
    [InlineData("QA")]
    [InlineData("DevOps")]
    [InlineData("")]
    public async Task ListedApproverWithoutAnOperatorRole_IsForbidden(string roles)
    {
        var arrange = Arrange([Requester(), Approver(roles)]);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            arrange.Handler.Handle(
                new DecideDeploymentRequestCommand(arrange.Request.Id, "Approved", ApproverId, "ok"),
                CancellationToken.None));

        Assert.Contains("operator role", exception.Message);
        Assert.Equal("PendingApproval", arrange.Request.Status);
        Assert.Null(arrange.Request.DecidedById);
        Assert.Empty(arrange.Deployments);
        Assert.Empty(arrange.Outbox.Added);
        Assert.Equal(0, arrange.UnitOfWork.SaveCount);
    }

    [Fact]
    public async Task UserWhoIsNotInTheActiveDirectory_IsForbidden()
    {
        var arrange = Arrange([Requester()]);

        var exception = await Assert.ThrowsAsync<ForbiddenException>(() =>
            arrange.Handler.Handle(
                new DecideDeploymentRequestCommand(arrange.Request.Id, "Approved", ApproverId, null),
                CancellationToken.None));

        Assert.Contains("active user", exception.Message);
        Assert.Equal("PendingApproval", arrange.Request.Status);
        Assert.Equal(0, arrange.UnitOfWork.SaveCount);
    }

    [Fact]
    public async Task ListedDeveloperApprover_CanApprove_AndQueuesDeploymentsAndTheDecisionMail()
    {
        var arrange = Arrange([Requester(), Approver("Developer")]);

        var result = await arrange.Handler.Handle(
            new DecideDeploymentRequestCommand(arrange.Request.Id, "Approved", ApproverId, "Looks good"),
            CancellationToken.None);

        Assert.Equal("Approved", result.Status);
        Assert.Equal(ApproverId, result.DecidedById);
        Assert.Single(arrange.Deployments);
        Assert.Equal(1, arrange.UnitOfWork.SaveCount);

        var email = Assert.Single(arrange.History);
        Assert.Equal("deployment_decision", email.Kind);

        var queued = Assert.Single(arrange.Outbox.Added);
        Assert.Equal(EmailOutboxKind.DeploymentRequestDecision, queued.Kind);
        Assert.Null(queued.DeploymentTrackerId);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("ReleaseManager")]
    [InlineData("Developer")]
    [InlineData("Viewer, ReleaseManager")]
    public async Task AnyActiveOperatorRole_IsAccepted(string roles)
    {
        var arrange = Arrange([Requester(), new DirectoryUser(ApproverId, "Approver", "approver@example.com", roles)]);

        var result = await arrange.Handler.Handle(
            new DecideDeploymentRequestCommand(arrange.Request.Id, "Rejected", ApproverId, "Not today"),
            CancellationToken.None);

        Assert.Equal("Rejected", result.Status);
        Assert.Equal(ApproverId, result.DecidedById);
        Assert.Empty(arrange.Deployments);
        Assert.Equal(1, arrange.UnitOfWork.SaveCount);
    }

    [Fact]
    public async Task AdminNotListedAsApprover_CanOverride_AndIsRecordedAsDecider()
    {
        var arrange = Arrange([Requester(), Approver(), Admin()]);

        var result = await arrange.Handler.Handle(
            new DecideDeploymentRequestCommand(arrange.Request.Id, "Approved", AdminId, "Admin override"),
            CancellationToken.None);

        Assert.Equal("Approved", result.Status);
        Assert.Equal(AdminId, result.DecidedById);
        Assert.Equal("Admin override", result.DecisionNote);
        Assert.Single(arrange.Deployments);
        Assert.Equal(1, arrange.UnitOfWork.SaveCount);
        Assert.Single(arrange.Outbox.Added);
    }

    [Fact]
    public async Task NonAdminOperatorNotListedAsApprover_IsForbidden()
    {
        var arrange = Arrange([Requester(), Approver(), new DirectoryUser(AdminId, "Other", "other@example.com", "Developer")]);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            arrange.Handler.Handle(
                new DecideDeploymentRequestCommand(arrange.Request.Id, "Approved", AdminId, null),
                CancellationToken.None));

        Assert.Equal("PendingApproval", arrange.Request.Status);
        Assert.Equal(0, arrange.UnitOfWork.SaveCount);
    }

    [Fact]
    public async Task RequesterWhoIsAlsoAnAdmin_CannotDecideTheirOwnRequest()
    {
        var requesterAdmin = new DirectoryUser(RequesterId, "Requester Admin", "requester@example.com", "Admin");
        var arrange = Arrange([requesterAdmin, Approver()], requestedById: RequesterId);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            arrange.Handler.Handle(
                new DecideDeploymentRequestCommand(arrange.Request.Id, "Approved", RequesterId, null),
                CancellationToken.None));

        Assert.Equal("PendingApproval", arrange.Request.Status);
        Assert.Empty(arrange.Deployments);
        Assert.Equal(0, arrange.UnitOfWork.SaveCount);
    }

    private sealed class FakeUserDirectory(IReadOnlyList<DirectoryUser> users) : IUserDirectory
    {
        public Task<IReadOnlyList<DirectoryUser>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(users);
    }

    private sealed class RecordingEmailHistory(List<EmailMessage> emails) : IEmailRepository
    {
        public Task<List<EmailMessage>> GetAllAsync(
            Guid? productId = null,
            CancellationToken cancellationToken = default) => Task.FromResult(emails.ToList());

        public void Add(EmailMessage email) => emails.Add(email);
    }

    private sealed class FakeDeploymentRequests(DeploymentRequest request) : IDeploymentRequestRepository
    {
        public Task<DeploymentRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DeploymentRequest?>(id == request.Id ? request : null);

        public Task<List<DeploymentRequest>> GetByProductIdAsync(
            Guid productId,
            Guid? releaseId = null,
            CancellationToken cancellationToken = default) => Task.FromResult(new List<DeploymentRequest> { request });

        public Task<List<DeploymentRequest>> GetAllAsync(
            Guid? productId = null,
            CancellationToken cancellationToken = default) => Task.FromResult(new List<DeploymentRequest> { request });

        public void Add(DeploymentRequest added) { }
        public void Update(DeploymentRequest updated) { }
    }

    private sealed class RecordingDeploymentRepository(List<Deployment> deployments) : IDeploymentRepository
    {
        public Task<Deployment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Deployment?>(null);

        public Task<List<Deployment>> GetByReleaseIdAsync(Guid releaseId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<Deployment>());

        public Task<List<Deployment>> GetByServiceIdAsync(Guid serviceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<Deployment>());

        public Task<List<Deployment>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<Deployment>());

        public Task<List<Deployment>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(deployments.ToList());

        public Task<Deployment?> GetLatestSucceededAsync(
            Guid serviceId,
            Guid environmentId,
            CancellationToken cancellationToken = default) => Task.FromResult<Deployment?>(null);

        public void Add(Deployment deployment) => deployments.Add(deployment);
        public void Update(Deployment deployment) { }
        public void Delete(Deployment deployment) { }
    }

    private sealed class SingleProductRepository(Product product) : IProductRepository
    {
        public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Product?>(id == product.Id ? product : null);

        public Task<Product?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
            Task.FromResult<Product?>(product.Slug == slug ? product : null);

        public Task<List<Product>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<Product> { product });

        public void Add(Product added) { }
        public void Update(Product updated) { }
        public void Delete(Product deleted) { }
    }

    private sealed class SingleReleaseRepository(Release release) : IReleaseRepository
    {
        public Task<Release?> GetByIdAsync(Guid productId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Release?>(id == release.Id && productId == release.ProductId ? release : null);

        public Task<List<Release>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<Release> { release });

        public void Add(Release added) { }
        public void Update(Release updated) { }
        public void Delete(Release deleted) { }
    }

    private sealed class EnvironmentRepository(Product product) : IEnvironmentRepository
    {
        public Task<DeploymentEnvironment?> GetByIdAsync(
            Guid productId,
            Guid id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(product.Environments.FirstOrDefault(environment => environment.Id == id));

        public Task<List<DeploymentEnvironment>> GetByProductIdAsync(
            Guid productId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(product.Environments.ToList());

        public void Add(DeploymentEnvironment environment) { }
        public void Update(DeploymentEnvironment environment) { }
        public void Delete(DeploymentEnvironment environment) { }
    }

    private sealed class RecordingUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(0);
        }
    }
}
