using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Emails;

/// <summary>The columns the outbox worker needs to decide what to send next.</summary>
public sealed record PendingEmailRow(
    Guid Id,
    Guid? DeploymentTrackerId,
    EmailOutboxKind Kind,
    int OrderKey,
    DateTime NextAttemptAtUtc);

/// <summary>
/// Head-of-queue selection for the outbox worker. Split out of the worker so the ordering
/// rule ("never send update N+1 before N") can be tested without a database.
/// </summary>
public static class EmailOutboxOrdering
{
    /// <summary>
    /// Picks the rows that may be sent now: a due reminder for a tracker is always allowed,
    /// because it is outside the mail thread. Thread mails go one at a time, in
    /// <see cref="PendingEmailRow.OrderKey"/> order. A row that is still pending but not yet
    /// due (it is in retry backoff) blocks every later row of the same tracker, so update
    /// N+1 can never overtake update N. Only Pending rows are candidates: once a head row
    /// is Sent or Failed (parked after max attempts) the next row is free to go.
    /// <para>
    /// The worker's claim query in <c>EmailOutboxWorker</c> applies the same rule in SQL;
    /// keep the two in sync.
    /// </para>
    /// </summary>
    public static IReadOnlyList<PendingEmailRow> SelectSendable(
        IReadOnlyList<PendingEmailRow> candidates,
        DateTime nowUtc,
        int maxThreadMailsPerTracker = 1)
    {
        var result = new List<PendingEmailRow>();

        // Reminders and server notifications are not part of the tracker thread, so they are
        // not held back by pending updates or by one another.
        result.AddRange(candidates.Where(row =>
            !row.Kind.IsThreadKind() && row.NextAttemptAtUtc <= nowUtc));

        var max = Math.Max(1, maxThreadMailsPerTracker);

        foreach (var group in candidates
            .Where(row => row.Kind.IsThreadKind())
            .GroupBy(row => row.DeploymentTrackerId))
        {
            var taken = 0;

            foreach (var row in group.OrderBy(row => row.OrderKey).ThenBy(row => row.Id))
            {
                // A pending row that is not due yet blocks every later row of this tracker.
                if (row.NextAttemptAtUtc > nowUtc)
                    break;

                result.Add(row);

                if (++taken == max)
                    break;
            }
        }

        return result;
    }
}
