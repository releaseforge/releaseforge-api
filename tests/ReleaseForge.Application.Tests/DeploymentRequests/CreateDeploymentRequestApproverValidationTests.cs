using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentRequests.Commands.CreateDeploymentRequest;
using ReleaseForge.Application.DeploymentRequests.Emails;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Tests.DeploymentTrackers;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentRequests;

public class CreateDeploymentRequestApproverValidationTests
{
    private static readonly Guid RequesterId = Guid.NewGuid();
    private static readonly Guid ApproverId = Guid.NewGuid();

    private static (CreateDeploymentRequestCommandHandler Handler, FakeDeploymentRequests Requests, RecordingUnitOfWork UnitOfWork, Product Product, Release Release)
        Arrange(params DirectoryUser[] users) =>
        ArrangeWith(new PassthroughSanitizer(), users);

    private static (CreateDeploymentRequestCommandHandler Handler, FakeDeploymentRequests Requests, RecordingUnitOfWork UnitOfWork, Product Product, Release Release)
        ArrangeWith(IHtmlSanitizer sanitizer, params DirectoryUser[] users)
    {
        var all = ArrangeAll(sanitizer, users);
        return (all.Handler, all.Requests, all.UnitOfWork, all.Product, all.Release);
    }

    private static (CreateDeploymentRequestCommandHandler Handler, FakeDeploymentRequests Requests, FakeEmailRepository Emails, FakeEmailOutboxRepository Outbox, RecordingUnitOfWork UnitOfWork, Product Product, Release Release)
        ArrangeAll(IHtmlSanitizer sanitizer, params DirectoryUser[] users)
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

        var requests = new FakeDeploymentRequests();
        var emails = new FakeEmailRepository();
        var outbox = new FakeEmailOutboxRepository();
        var unitOfWork = new RecordingUnitOfWork();

        var handler = new CreateDeploymentRequestCommandHandler(
            new SingleProductRepository(product),
            new SingleReleaseRepository(release),
            new EnvironmentRepository(product),
            requests,
            new ServerEmailQueue(emails, outbox, DeploymentEmailSettings.Default),
            new FakeUserDirectory(users),
            sanitizer,
            new DeploymentRequestEmailBuilder(DeploymentEmailSettings.Default, sanitizer),
            unitOfWork);

        return (handler, requests, emails, outbox, unitOfWork, product, release);
    }

    private static CreateDeploymentRequestCommand Command(
        Product product,
        Release release,
        params Guid[] approverIds) =>
        new(
            product.Id,
            release.Id,
            product.Environments.Single().Id,
            release.Items.Select(item => item.ServiceId).ToList(),
            "Application",
            [],
            [],
            [],
            "<p>Deploy the cart fix</p>",
            null,
            [.. approverIds],
            [],
            RequesterId,
            null);

    [Theory]
    [InlineData("Admin")]
    [InlineData("ReleaseManager")]
    [InlineData("Developer")]
    [InlineData("Admin, ReleaseManager")]
    public async Task Approvers_WhoHoldAnOperatorRole_AreAccepted(string roles)
    {
        var (handler, requests, unitOfWork, product, release) = Arrange(
            new DirectoryUser(RequesterId, "Requester", "requester@example.com", "Developer"),
            new DirectoryUser(ApproverId, "Approver", "approver@example.com", roles));

        var result = await handler.Handle(Command(product, release, ApproverId), CancellationToken.None);

        Assert.Equal([ApproverId], result.ApproverIds);
        Assert.Single(requests.Added);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Theory]
    [InlineData("Viewer")]
    [InlineData("QA")]
    [InlineData("DevOps")]
    [InlineData("")]
    public async Task Approvers_WithoutAnOperatorRole_AreRejected(string roles)
    {
        var (handler, requests, unitOfWork, product, release) = Arrange(
            new DirectoryUser(RequesterId, "Requester", "requester@example.com", "Developer"),
            new DirectoryUser(ApproverId, "Approver", "approver@example.com", roles));

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.Handle(Command(product, release, ApproverId), CancellationToken.None));

        Assert.Contains("ApproverIds", exception.Errors.Keys);
        Assert.Contains("operator role", exception.Errors["ApproverIds"].Single());
        Assert.Empty(requests.Added);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task Approvers_WhoAreUnknownUsers_AreRejected()
    {
        var (handler, requests, unitOfWork, product, release) = Arrange(
            new DirectoryUser(RequesterId, "Requester", "requester@example.com", "Developer"));

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.Handle(Command(product, release, ApproverId), CancellationToken.None));

        Assert.Contains("ApproverIds", exception.Errors.Keys);
        Assert.Empty(requests.Added);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task OneValidApproverAndOneViewer_IsRejected()
    {
        var viewerId = Guid.NewGuid();
        var (handler, requests, _, product, release) = Arrange(
            new DirectoryUser(RequesterId, "Requester", "requester@example.com", "Developer"),
            new DirectoryUser(ApproverId, "Approver", "approver@example.com", "Developer"),
            new DirectoryUser(viewerId, "Viewer", "viewer@example.com", "Viewer"));

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            handler.Handle(Command(product, release, ApproverId, viewerId), CancellationToken.None));

        Assert.Contains("ApproverIds", exception.Errors.Keys);
        Assert.Empty(requests.Added);
    }

    [Fact]
    public async Task NotesHtml_IsSanitizedOnWrite()
    {
        var (handler, requests, _, product, release) = ArrangeWith(
            new ReleaseForge.Infrastructure.Security.HtmlSanitizerService(),
            new DirectoryUser(RequesterId, "Requester", "requester@example.com", "Developer"),
            new DirectoryUser(ApproverId, "Approver", "approver@example.com", "Developer"));

        var command = Command(product, release, ApproverId) with
        {
            NotesHtml =
                "<p>Deploy <strong>checkout-api</strong></p>" +
                "<script>alert(1)</script>" +
                "<img src=x onerror=alert(1)>" +
                "<img src=\"data:image/png;base64,iVBORw0KGgo=\" alt=\"inline\">"
        };

        var result = await handler.Handle(command, CancellationToken.None);

        var saved = Assert.Single(requests.Added);
        Assert.Equal(saved.NotesHtml, result.NotesHtml);
        Assert.Contains("<strong>checkout-api</strong>", saved.NotesHtml);
        Assert.Contains("data:image/png;base64,iVBORw0KGgo=", saved.NotesHtml);
        Assert.DoesNotContain("<script", saved.NotesHtml);
        Assert.DoesNotContain("onerror", saved.NotesHtml);
        Assert.DoesNotContain("alert(1)", saved.NotesHtml);
    }

    [Fact]
    public async Task ApprovalEmail_IsBuiltOnTheServer_WithSanitizedNotes()
    {
        var sanitizer = new ReleaseForge.Infrastructure.Security.HtmlSanitizerService();
        var (handler, requests, emails, outbox, _, product, release) = ArrangeAll(
            sanitizer,
            new DirectoryUser(RequesterId, "Requester", "requester@example.com", "Developer"),
            new DirectoryUser(ApproverId, "Approver", "approver@example.com", "Developer"));

        var command = Command(product, release, ApproverId) with
        {
            NotesHtml = "<p>Deploy <strong>checkout-api</strong></p><script>alert(1)</script>"
        };

        await handler.Handle(command, CancellationToken.None);

        var saved = Assert.Single(requests.Added);
        var email = Assert.Single(emails.Added);
        Assert.Equal("deployment_approval", email.Kind);
        Assert.Equal(saved.Id, email.RequestId);
        Assert.Contains("approver@example.com", email.To);
        Assert.Contains("Approval needed:", email.Subject);
        Assert.Contains("<strong>checkout-api</strong>", email.Html);
        Assert.DoesNotContain("<script", email.Html);
        Assert.DoesNotContain("alert(1)", email.Html);

        var queued = Assert.Single(outbox.Added);
        Assert.Equal(EmailOutboxKind.DeploymentRequestApproval, queued.Kind);
        Assert.Null(queued.DeploymentTrackerId);
        Assert.Equal("approver@example.com", queued.ToEmails);
        Assert.Equal(email.Subject, queued.Subject);
        Assert.Contains("Approval needed:", queued.Subject);
        Assert.Matches(@"^<[0-9a-f]{32}@releaseforge\.local>$", queued.MessageId);
    }

    private sealed class FakeEmailRepository : IEmailRepository
    {
        public List<EmailMessage> Added { get; } = [];

        public Task<List<EmailMessage>> GetAllAsync(
            Guid? productId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(productId is null
                ? Added.ToList()
                : Added.Where(email => email.ProductId == productId).ToList());

        public void Add(EmailMessage email) => Added.Add(email);
    }

    private sealed class FakeUserDirectory(IReadOnlyList<DirectoryUser> users) : IUserDirectory
    {
        public Task<IReadOnlyList<DirectoryUser>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(users);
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

    private sealed class FakeDeploymentRequests : IDeploymentRequestRepository
    {
        public List<DeploymentRequest> Added { get; } = [];

        public Task<DeploymentRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Added.FirstOrDefault(request => request.Id == id));

        public Task<List<DeploymentRequest>> GetByProductIdAsync(
            Guid productId,
            Guid? releaseId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Added.Where(request => request.ProductId == productId).ToList());

        public Task<List<DeploymentRequest>> GetAllAsync(
            Guid? productId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(productId is null
                ? Added.ToList()
                : Added.Where(request => request.ProductId == productId).ToList());

        public void Add(DeploymentRequest request) => Added.Add(request);
        public void Update(DeploymentRequest request) { }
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
