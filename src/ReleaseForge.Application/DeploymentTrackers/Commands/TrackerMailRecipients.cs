using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentTrackers.Commands;

/// <summary>Keeps the pending reminder in step with the recipient list.</summary>
internal static class TrackerMailRecipients
{
    public static async Task RedirectPendingAsync(
        IEmailOutboxRepository outbox,
        DeploymentTracker tracker,
        CancellationToken cancellationToken)
    {
        var pending = await outbox.GetPendingForTrackerAsync(tracker.Id, cancellationToken);

        if (pending.Count == 0)
            return;

        var to = DeploymentEmailBuilder.ToEmails(tracker);
        var cc = DeploymentEmailBuilder.CcEmails(tracker);

        foreach (var message in pending)
            message.RedirectTo(to, cc);
    }
}
