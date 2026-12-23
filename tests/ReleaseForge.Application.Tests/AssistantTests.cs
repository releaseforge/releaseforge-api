using ReleaseForge.Application.Assistant;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Tests.DeploymentTrackers;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests;

public class AssistantTests
{
    private static readonly Guid OwnerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ApproverId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static (
        FakeProducts Products,
        FakeServices Services,
        FakeReleases Releases,
        FakeDeployments Deployments,
        FakeDeploymentRequests Requests,
        FakeTrackerRepository Trackers,
        FakeUsers Users,
        FakeChatClient Ai) Arrange(bool withFailedDeployment = false)
    {
        var product = new Product("Ironfleet", "Logistics platform", OwnerId);
        var service = product.CreateService("ironfleet-api", ServiceKind.Api, null, "https://github.com/example/api", "main", null, OwnerId);
        service.CreatePipeline("build");
        var environment = product.CreateEnvironment("Production");
        var release = product.CreateRelease("1.2.3", "Cart fix", "Fixes checkout");
        release.AddItem(service.Id, "1.2.3");
        release.Plan();

        var deployment = new Deployment(service.Id, release.Id, environment.Id, "1.2.3");
        deployment.Start();
        deployment.Succeed();

        var deploymentList = new List<Deployment> { deployment };

        if (withFailedDeployment)
        {
            var failed = new Deployment(service.Id, null, environment.Id, "9.9.9");
            failed.Start();
            failed.Fail();
            failed.SetLog("Applying migration AddOrders\nNpgsql.PostgresException: 42P07: relation \"order_items\" already exists\nConnection string used: Host=db.internal;Password=secret123\nDeployment failed.");
            deploymentList.Add(failed);
        }

        var tracker = new DeploymentTracker(
            "Checkout release",
            "Ship the cart fix",
            "Production",
            new DateTime(2026, 12, 15, 11, 0, 0, DateTimeKind.Utc),
            OwnerId,
            [("vivek.lakhataria@p99soft.com", DeploymentRecipientType.To)]);
        tracker.Start();
        tracker.AddUpdate(
            1,
            new DateTime(2026, 12, 15, 9, 0, 0, DateTimeKind.Utc),
            "Sarah Wilson",
            OwnerId,
            DeploymentUpdateAuthorRole.DevOps,
            "payments-api",
            DeploymentUpdateStatus.Verified,
            "Smoke checks passed",
            "<p>All 12 checks passed on <strong>v2.0.1</strong></p>",
            "Ran 12 checks");
        tracker.Close(DeploymentTrackerStatus.Success);

        var request = new DeploymentRequest(
            product.Id,
            release.Id,
            environment.Id,
            [service.Id],
            "Application",
            ["Backend"],
            [],
            [],
            "<p>Please approve the cart fix</p>",
            OwnerId,
            [ApproverId],
            [],
            OwnerId,
            null);
        request.Decide(ApproverId, "Approved", "Looks good");

        return (
            new FakeProducts([product]),
            new FakeServices([service]),
            new FakeReleases([release]),
            new FakeDeployments(deploymentList),
            new FakeDeploymentRequests([request]),
            new FakeTrackerRepository { Tracker = tracker },
            new FakeUsers([new DirectoryUser(OwnerId, "Sarah Wilson", "sarah.wilson@releaseforge.io", "ReleaseManager")]),
            new FakeChatClient("Approved."));
    }

    private static AskAssistantQueryHandler Handler(
        FakeProducts products,
        FakeServices services,
        FakeReleases releases,
        FakeDeployments deployments,
        FakeDeploymentRequests requests,
        FakeTrackerRepository trackers,
        FakeUsers users,
        FakeChatClient ai) =>
        new(products, services, releases, deployments, requests, trackers, users, ai);

    [Fact]
    public async Task TheContext_ContainsAllFeatures_AndTheAnswerIsReturned()
    {
        var data = Arrange();

        var result = await Handler(
            data.Products, data.Services, data.Releases, data.Deployments,
            data.Requests, data.Trackers, data.Users, data.Ai)
            .Handle(new AskAssistantQuery("What features exist in ReleaseForge?", null), CancellationToken.None);

        Assert.Equal("Approved.", result.Answer);

        var system = data.Ai.System!;
        Assert.Contains("SUMMARY:", system);
        Assert.Contains("How ReleaseForge works:", system);
        Assert.Contains("Answer rules:", system);
        Assert.Contains("pipelines: build", system);
        Assert.Contains("Team:", system);
        Assert.Contains("Ironfleet", system);
        Assert.Contains("ironfleet-api (Api)", system);
        Assert.Contains("Production", system);
        Assert.Contains("Release 1.2.3", system);
        Assert.Contains("DEPLOYMENTS", system);
        Assert.Contains("status: Succeeded", system);
        Assert.Contains("DEPLOYMENT REQUESTS", system);
        Assert.Contains("Approved", system);
        Assert.Contains("Please approve the cart fix", system);
        Assert.Contains("DEPLOYMENT TRACKERS", system);
        Assert.Contains("Checkout release", system);
        Assert.Contains("Smoke checks passed", system);
        Assert.Contains("All 12 checks passed on v2.0.1", system);
        Assert.DoesNotContain("<p>", system);
        Assert.Contains("USERS", system);
        Assert.Contains("Sarah Wilson", system);

        // Outbox rows, recipients, attachment names and user email addresses stay out of
        // the prompt: the snapshot carries no contact data.
        Assert.DoesNotContain("EMAIL OUTBOX", system);
        Assert.DoesNotContain("vivek.lakhataria@p99soft.com", system);
        Assert.DoesNotContain("sarah.wilson@releaseforge.io", system);
        Assert.DoesNotContain("Recipients:", system);
        Assert.DoesNotContain("attachments:", system);

        var userMessage = Assert.Single(data.Ai.Messages);
        Assert.Equal("user", userMessage.Role);
        Assert.Equal("What features exist in ReleaseForge?", userMessage.Content);
    }

    [Fact]
    public async Task HistoryIsPassedInOrder_AndTheQuestionComesLast()
    {
        var data = Arrange();
        var history = new List<AssistantMessageDto>
        {
            new("user", "Which products exist?"),
            new("assistant", "Ironfleet."),
            new("system", "ignored role"),
        };

        await Handler(
            data.Products, data.Services, data.Releases, data.Deployments,
            data.Requests, data.Trackers, data.Users, data.Ai)
            .Handle(new AskAssistantQuery("Who owns it?", history), CancellationToken.None);

        Assert.Equal(3, data.Ai.Messages.Count);
        Assert.Equal("Which products exist?", data.Ai.Messages[0].Content);
        Assert.Equal("assistant", data.Ai.Messages[1].Role);
        Assert.Equal("Who owns it?", data.Ai.Messages[2].Content);
    }

    [Fact]
    public async Task MarkdownIsRemovedFromTheAnswer()
    {
        var data = Arrange();
        data.Ai.Reply = "**Answer**\n\n### Details\n- Use `ironfleet-api`";

        var result = await Handler(
            data.Products, data.Services, data.Releases, data.Deployments,
            data.Requests, data.Trackers, data.Users, data.Ai)
            .Handle(new AskAssistantQuery("What features exist?", null), CancellationToken.None);

        Assert.Equal("Answer\nDetails\n- Use ironfleet-api", result.Answer);
    }

    [Fact]
    public async Task AFailedDeploymentLog_AppearsInTheContext()
    {
        var data = Arrange(withFailedDeployment: true);

        await Handler(
            data.Products, data.Services, data.Releases, data.Deployments,
            data.Requests, data.Trackers, data.Users, data.Ai)
            .Handle(new AskAssistantQuery("Why did the last deployment fail?", null), CancellationToken.None);

        Assert.Contains("Failure log excerpt:", data.Ai.System);
        Assert.Contains("42P07", data.Ai.System);
        Assert.DoesNotContain("secret123", data.Ai.System);
        Assert.Contains("Npgsql.PostgresException", data.Ai.System);
        Assert.Contains("Failed: 1", data.Ai.System);
    }

    [Fact]
    public async Task AFailingAiCall_ReturnsAHelpfulAnswerInsteadOfThrowing()
    {
        var data = Arrange();
        data.Ai.Fails = true;

        var result = await Handler(
            data.Products, data.Services, data.Releases, data.Deployments,
            data.Requests, data.Trackers, data.Users, data.Ai)
            .Handle(new AskAssistantQuery("Who owns it?", null), CancellationToken.None);

        Assert.Contains("Ollama", result.Answer);
    }

    private sealed class FakeProducts(IReadOnlyList<Product> items) : IProductRepository
    {
        public Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.FirstOrDefault(item => item.Id == id));

        public Task<Product?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.FirstOrDefault(item => item.Slug == slug));

        public Task<List<Product>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(items.ToList());

        public void Add(Product product) { }
        public void Update(Product product) { }
        public void Delete(Product product) { }
    }

    private sealed class FakeServices(IReadOnlyList<Service> items) : IServiceRepository
    {
        public Task<Service?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.FirstOrDefault(item => item.Id == id));

        public Task<List<Service>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.Where(item => item.ProductId == productId).ToList());

        public void Add(Service service) { }
        public void Update(Service service) { }
        public void Delete(Service service) { }
    }

    private sealed class FakeReleases(IReadOnlyList<Release> items) : IReleaseRepository
    {
        public Task<Release?> GetByIdAsync(Guid productId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.FirstOrDefault(item => item.Id == id && item.ProductId == productId));

        public Task<List<Release>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.Where(item => item.ProductId == productId).ToList());

        public void Add(Release release) { }
        public void Update(Release release) { }
        public void Delete(Release release) { }
    }

    private sealed class FakeDeployments(IReadOnlyList<Deployment> items) : IDeploymentRepository
    {
        public Task<Deployment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.FirstOrDefault(item => item.Id == id));

        public Task<List<Deployment>> GetByReleaseIdAsync(Guid releaseId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.Where(item => item.ReleaseId == releaseId).ToList());

        public Task<List<Deployment>> GetByServiceIdAsync(Guid serviceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.Where(item => item.ServiceId == serviceId).ToList());

        public Task<List<Deployment>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.ToList());

        public Task<List<Deployment>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(items.ToList());

        public Task<Deployment?> GetLatestSucceededAsync(Guid serviceId, Guid environmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.FirstOrDefault(item => item.ServiceId == serviceId && item.EnvironmentId == environmentId));

        public void Add(Deployment deployment) { }
        public void Update(Deployment deployment) { }
        public void Delete(Deployment deployment) { }
    }

    private sealed class FakeDeploymentRequests(IReadOnlyList<DeploymentRequest> items) : IDeploymentRequestRepository
    {
        public Task<DeploymentRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.FirstOrDefault(item => item.Id == id));

        public Task<List<DeploymentRequest>> GetByProductIdAsync(Guid productId, Guid? releaseId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.Where(item => item.ProductId == productId).ToList());

        public Task<List<DeploymentRequest>> GetAllAsync(Guid? productId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(items.ToList());

        public void Add(DeploymentRequest request) { }
        public void Update(DeploymentRequest request) { }
    }

    private sealed class FakeUsers(IReadOnlyList<DirectoryUser> items) : IUserDirectory
    {
        public Task<IReadOnlyList<DirectoryUser>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(items);
    }

    private sealed class FakeChatClient(string reply) : IAiClient
    {
        public bool Fails { get; set; }
        public string? System { get; private set; }
        public List<AiChatMessage> Messages { get; } = [];

        public string Reply { get; set; } = reply;

        public Task<string> CompleteJsonAsync(string system, string user, CancellationToken ct) =>
            Task.FromResult("{}");

        public Task<string> CompleteChatAsync(
            string system,
            IReadOnlyList<AiChatMessage> messages,
            CancellationToken ct)
        {
            System = system;
            Messages.AddRange(messages);

            if (Fails)
                throw new HttpRequestException("connection refused");

            return Task.FromResult(Reply);
        }
    }
}
