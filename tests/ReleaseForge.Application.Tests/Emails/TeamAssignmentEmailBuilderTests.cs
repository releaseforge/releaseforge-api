using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.Emails;

public class TeamAssignmentEmailBuilderTests
{
    [Fact]
    public void CrLfInTeamNames_IsStrippedFromTheSubject_AndAddressesHaveNoLineBreaks()
    {
        var product = new Product("Checkout\r\nBcc: attacker@example.com", null);
        var service = product.CreateService(
            "api\nX-Injected: yes",
            ServiceKind.Api,
            description: null,
            repositoryUrl: null,
            defaultBranch: null,
            path: null,
            devOpsOwnerId: null);
        var memberId = Guid.NewGuid();
        var member = new DirectoryUser(
            memberId,
            "Member\r\nBcc: evil@example.com",
            "member@example.com\r\nBcc: evil@example.com",
            "Developer");
        service.SetMembers([(memberId, "Developer")]);

        var builder = new TeamAssignmentEmailBuilder(DeploymentEmailSettings.Default);

        var email = builder.BuildForService(product, service, [member]);

        Assert.NotNull(email);
        Assert.DoesNotContain('\r', email!.Subject);
        Assert.DoesNotContain('\n', email.Subject);
        Assert.StartsWith("You're on the Checkout Bcc: attacker@example.com", email.Subject);
        Assert.Contains("api X-Injected: yes", email.Subject);
        Assert.Single(email.To);
        Assert.DoesNotContain('\r', email.To[0]);
        Assert.DoesNotContain('\n', email.To[0]);
    }
}
