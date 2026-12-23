using ReleaseForge.Application.DeploymentRequests.Emails;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Security;

namespace ReleaseForge.Application.Tests.DeploymentRequests;

public class DeploymentRequestEmailBuilderTests
{
    private static readonly Guid RequesterId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ApproverId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OwnerId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid NotifyId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private static readonly DirectoryUser Requester =
        new(RequesterId, "Requester <b>Evil</b>", "requester@example.com", "Developer");
    private static readonly DirectoryUser Approver =
        new(ApproverId, "Approver & Co", "approver@example.com", "ReleaseManager");
    private static readonly DirectoryUser Owner =
        new(OwnerId, "DevOps Owner", "owner@example.com", "DevOps");
    private static readonly DirectoryUser Notify =
        new(NotifyId, "Watcher", "watcher@example.com", "Viewer");

    private static DirectoryUser[] Users() => [Requester, Approver, Owner, Notify];

    private static (DeploymentRequestEmailBuilder Builder, DeploymentRequest Request, Product Product, Release Release, DeploymentEnvironment Environment)
        Arrange()
    {
        var product = new Product("Checkout <b>Portal</b>", null);
        var environment = product.CreateEnvironment("Production");
        var service = product.CreateService(
            "checkout-api",
            ServiceKind.Api,
            description: null,
            repositoryUrl: null,
            defaultBranch: null,
            path: null,
            devOpsOwnerId: OwnerId);
        var release = product.CreateRelease("2.0.1", "Cart fix", null);
        release.AddItem(service.Id, "2.0.1");

        var request = new DeploymentRequest(
            product.Id,
            release.Id,
            environment.Id,
            [service.Id],
            "Application",
            ["API"],
            [new DeploymentContributor { UserId = RequesterId, Role = "Developer" }],
            ["Backup taken"],
            "<p onclick=\"steal()\">Deploy notes</p><script>alert(1)</script>",
            OwnerId,
            [ApproverId],
            [NotifyId],
            RequesterId,
            DateTime.UtcNow.AddHours(1));

        var builder = new DeploymentRequestEmailBuilder(
            DeploymentEmailSettings.Default,
            new HtmlSanitizerService());

        return (builder, request, product, release, environment);
    }

    [Fact]
    public void ApprovalEmail_IsBuiltAndSanitizedOnTheServer_WithResolvedRecipients()
    {
        var (builder, request, product, release, environment) = Arrange();

        var email = builder.BuildApproval(
            request,
            product,
            release,
            environment,
            product.Services,
            Users());

        Assert.NotNull(email);
        Assert.Equal("deployment_approval", email!.Kind);
        Assert.Equal(product.Id, email.ProductId);
        Assert.Equal(request.Id, email.RequestId);

        // Owner and approvers are To; notify-only users are Cc and never duplicated.
        Assert.Contains("owner@example.com", email.To);
        Assert.Contains("approver@example.com", email.To);
        Assert.Equal(["watcher@example.com"], email.Cc);

        Assert.Contains("Checkout", email.Subject);
        Assert.Contains("2.0.1", email.Subject);
        Assert.DoesNotContain('\n', email.Subject);

        // Notes survive the allowlist but scripts and handlers do not.
        Assert.Contains("Deploy notes", email.Html);
        Assert.DoesNotContain("<script", email.Html);
        Assert.DoesNotContain("alert(1)", email.Html);
        Assert.DoesNotContain("onclick", email.Html);

        // Client-influenced product and user names are HTML-escaped.
        Assert.DoesNotContain("<b>Portal</b>", email.Html);
        Assert.DoesNotContain("<b>Evil</b>", email.Html);
        Assert.Contains("&lt;b&gt;Portal&lt;/b&gt;", email.Html);
        Assert.Contains("Requester &lt;b&gt;Evil&lt;/b&gt;", email.Html);

        // Plain-text alternative strips the script too.
        Assert.DoesNotContain("alert(1)", email.Text);
        Assert.Contains("Deploy notes", email.Text);
    }

    [Fact]
    public void DecisionEmail_EscapesTheDecisionNote_AndIncludesRequesterAndApprovers()
    {
        var (builder, request, product, release, environment) = Arrange();
        request.Decide(ApproverId, "Rejected", "<script>bad()</script> Not ready & risky");

        var email = builder.BuildDecision(
            request,
            product,
            release,
            environment,
            product.Services,
            Users());

        Assert.NotNull(email);
        Assert.Equal("deployment_decision", email!.Kind);
        Assert.Contains("requester@example.com", email.To);
        Assert.Contains("owner@example.com", email.To);
        Assert.Contains("approver@example.com", email.To);
        Assert.Equal(["watcher@example.com"], email.Cc);
        Assert.Contains("rejected", email.Subject, StringComparison.OrdinalIgnoreCase);

        Assert.DoesNotContain("<script>bad()", email.Html);
        Assert.Contains("&lt;script&gt;bad()&lt;/script&gt;", email.Html);
        Assert.Contains("Not ready &amp; risky", email.Html);
        Assert.DoesNotContain("onclick", email.Html);
        Assert.DoesNotContain("<script", email.Html);
    }

    [Fact]
    public void ApprovalEmail_IsSkippedWhenTheRequesterIsUnknown()
    {
        var (builder, request, product, release, environment) = Arrange();

        var email = builder.BuildApproval(
            request,
            product,
            release,
            environment,
            product.Services,
            [Approver, Owner]);

        Assert.Null(email);
    }

    [Fact]
    public void DecisionEmail_IsSkippedWhenTheDeciderIsUnknown()
    {
        var (builder, request, product, release, environment) = Arrange();
        request.Decide(ApproverId, "Approved", null);

        var email = builder.BuildDecision(
            request,
            product,
            release,
            environment,
            product.Services,
            [Requester, Owner]);

        Assert.Null(email);
    }

    [Fact]
    public void CrLfInNamesAndAddresses_IsStrippedFromEveryMailHeader()
    {
        var product = new Product("Checkout\r\nBcc: attacker@example.com", null);
        var environment = product.CreateEnvironment("Production\nX-Injected: yes");
        var service = product.CreateService(
            "checkout-api",
            ServiceKind.Api,
            description: null,
            repositoryUrl: null,
            defaultBranch: null,
            path: null,
            devOpsOwnerId: OwnerId);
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
            "<p>Deploy notes</p>",
            OwnerId,
            [ApproverId],
            [NotifyId],
            RequesterId,
            DateTime.UtcNow.AddHours(1));

        var users = new DirectoryUser[]
        {
            new(RequesterId, "Requester\r\nBcc: evil@example.com", "requester@example.com", "Developer"),
            new(ApproverId, "Approver\nInjected", "approver@example.com\r\nBcc: evil@example.com", "ReleaseManager"),
            new(OwnerId, "Owner", "owner@example.com", "DevOps"),
            new(NotifyId, "Watcher", "watcher@example.com", "Viewer")
        };

        var builder = new DeploymentRequestEmailBuilder(
            DeploymentEmailSettings.Default,
            new HtmlSanitizerService());

        var email = builder.BuildApproval(
            request,
            product,
            release,
            environment,
            product.Services,
            users);

        Assert.NotNull(email);
        Assert.DoesNotContain('\r', email!.Subject);
        Assert.DoesNotContain('\n', email.Subject);
        Assert.Contains("Checkout Bcc: attacker@example.com", email.Subject);
        Assert.Contains("Production X-Injected: yes", email.Subject);
        Assert.All(email.To, address =>
        {
            Assert.DoesNotContain('\r', address);
            Assert.DoesNotContain('\n', address);
        });
        Assert.All(email.Cc, address =>
        {
            Assert.DoesNotContain('\r', address);
            Assert.DoesNotContain('\n', address);
        });
    }
}
