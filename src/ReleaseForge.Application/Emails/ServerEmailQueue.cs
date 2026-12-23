using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Emails;

/// <summary>
/// Records a server-built notification in the email history and queues it in the
/// transactional outbox so the background worker delivers it. Both rows are added to the
/// same unit of work as the change that triggered the mail.
/// </summary>
public sealed class ServerEmailQueue(
    IEmailRepository history,
    IEmailOutboxRepository outbox,
    DeploymentEmailSettings settings)
{
    public void Add(EmailMessage email)
    {
        ArgumentNullException.ThrowIfNull(email);

        var kind = email.Kind switch
        {
            "deployment_approval" => EmailOutboxKind.DeploymentRequestApproval,
            "deployment_decision" => EmailOutboxKind.DeploymentRequestDecision,
            "team_assignment" => EmailOutboxKind.TeamAssignment,
            _ => throw new ArgumentException($"Unsupported server email kind '{email.Kind}'.", nameof(email))
        };

        history.Add(email);

        var domain = string.IsNullOrWhiteSpace(settings.MessageIdDomain)
            ? DeploymentEmailSettings.DefaultMessageIdDomain
            : settings.MessageIdDomain.Trim();

        var messageId = $"<{Guid.NewGuid():N}@{domain}>";

        outbox.Add(EmailOutboxMessage.FromEmailMessage(email, kind, messageId, DateTime.UtcNow));
    }
}
