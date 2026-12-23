namespace ReleaseForge.Domain.Enums;

/// <summary>Which mail an outbox row represents.</summary>
public enum EmailOutboxKind
{
    /// <summary>Reminder of a tracked deployment; not part of the thread.</summary>
    Reminder = 0,

    /// <summary>First mail of a tracked deployment thread.</summary>
    Started = 1,

    /// <summary>An update in a tracked deployment thread.</summary>
    Update = 2,

    /// <summary>Closing mail of a tracked deployment thread.</summary>
    Closed = 3,

    /// <summary>Server-built notification that a deployment request awaits approval.</summary>
    DeploymentRequestApproval = 4,

    /// <summary>Server-built notification of an approved or rejected deployment request.</summary>
    DeploymentRequestDecision = 5,

    /// <summary>Server-built notification that a user was assigned to a product or service team.</summary>
    TeamAssignment = 6
}

/// <summary>Shared classification of outbox kinds.</summary>
public static class EmailOutboxKindExtensions
{
    /// <summary>
    /// Threaded mails belong to a tracked deployment and are sent strictly in
    /// <c>OrderKey</c> order. Everything else (reminders and server notifications) is
    /// independent of any other row.
    /// </summary>
    public static bool IsThreadKind(this EmailOutboxKind kind) =>
        kind is EmailOutboxKind.Started or EmailOutboxKind.Update or EmailOutboxKind.Closed;

    /// <summary>True for mails that are tied to one deployment tracker row.</summary>
    public static bool IsTrackerKind(this EmailOutboxKind kind) =>
        kind is EmailOutboxKind.Reminder or EmailOutboxKind.Started or EmailOutboxKind.Update or EmailOutboxKind.Closed;

    /// <summary>True for server notifications about requests or team assignments.</summary>
    public static bool IsServerNotification(this EmailOutboxKind kind) =>
        kind is EmailOutboxKind.DeploymentRequestApproval
            or EmailOutboxKind.DeploymentRequestDecision
            or EmailOutboxKind.TeamAssignment;
}
