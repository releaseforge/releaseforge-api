using System.Text.Json;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Domain.Entities;

/// <summary>
/// One queued mail. The row is written in the same transaction as the change it reports,
/// so a deployment update is never saved without its notification being queued, and a
/// failing SMTP server never fails the request.
/// </summary>
public class EmailOutboxMessage
{
    public const int EmailsMaxLength = 2000;
    public const int SubjectMaxLength = 300;
    public const int MessageIdMaxLength = 300;
    public const int LastErrorMaxLength = 1000;

    /// <summary>After this many failed attempts the row is parked as Failed.</summary>
    public const int MaxAttempts = 5;

    /// <summary>Delay before the next attempt, indexed by the attempt that just failed.</summary>
    private static readonly TimeSpan[] Backoff =
    [
        TimeSpan.FromMinutes(1),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(60)
    ];

    public Guid Id { get; private set; }

    /// <summary>Tracker this mail belongs to, null for server notifications (request/team mails).</summary>
    public Guid? DeploymentTrackerId { get; private set; }
    public EmailOutboxKind Kind { get; private set; }

    /// <summary>Update this mail reports, null for Started, Closed and Reminder.</summary>
    public int? UpdateSeq { get; private set; }

    /// <summary>
    /// Position of the mail inside the tracker conversation. The worker only sends the
    /// lowest pending key per tracker, which is how "no update N+1 before N" is enforced.
    /// Reminder uses -1 and is not part of the thread.
    /// </summary>
    public int OrderKey { get; private set; }

    /// <summary>Semicolon separated addresses; the mail client is given one header per address.</summary>
    public string ToEmails { get; private set; } = string.Empty;

    public string CcEmails { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string HtmlBody { get; private set; } = string.Empty;

    public string MessageId { get; private set; } = string.Empty;
    public string? InReplyTo { get; private set; }
    public string? References { get; private set; }

    /// <summary>JSON-serialized <see cref="EmailOutboxInlineImage"/> list for CID inline images.</summary>
    public string? InlineImagesJson { get; private set; }

    public EmailOutboxStatus Status { get; private set; }
    public int Attempts { get; private set; }
    public DateTime NextAttemptAtUtc { get; private set; }
    public string? LastError { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? SentAt { get; private set; }

    private EmailOutboxMessage() { }

    public EmailOutboxMessage(
        Guid? deploymentTrackerId,
        EmailOutboxKind kind,
        int? updateSeq,
        int orderKey,
        string toEmails,
        string ccEmails,
        string subject,
        string htmlBody,
        string messageId,
        string? inReplyTo,
        string? references,
        DateTime createdAtUtc,
        DateTime? dueAtUtc = null,
        IReadOnlyList<EmailOutboxInlineImage>? inlineImages = null)
    {
        if (kind.IsTrackerKind() && (deploymentTrackerId is null || deploymentTrackerId == Guid.Empty))
            throw new ArgumentException("The deployment tracker is required.", nameof(deploymentTrackerId));

        if (kind.IsServerNotification() && deploymentTrackerId is not null)
            throw new ArgumentException(
                "Server notifications are not tied to a deployment tracker.",
                nameof(deploymentTrackerId));

        if (string.IsNullOrWhiteSpace(toEmails) && string.IsNullOrWhiteSpace(ccEmails))
            throw new ArgumentException("At least one recipient address is required.", nameof(toEmails));

        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(htmlBody);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        if (subject.Length > SubjectMaxLength)
            throw new ArgumentException($"The subject cannot exceed {SubjectMaxLength} characters.", nameof(subject));

        if (toEmails.Length > EmailsMaxLength || ccEmails.Length > EmailsMaxLength)
            throw new ArgumentException($"The address list cannot exceed {EmailsMaxLength} characters.", nameof(toEmails));

        if (messageId.Length > MessageIdMaxLength)
            throw new ArgumentException($"The message id cannot exceed {MessageIdMaxLength} characters.", nameof(messageId));

        Id = Guid.NewGuid();
        DeploymentTrackerId = deploymentTrackerId;
        Kind = kind;
        UpdateSeq = updateSeq;
        OrderKey = orderKey;
        ToEmails = toEmails.Trim();
        CcEmails = ccEmails.Trim();
        Subject = subject.Trim();
        HtmlBody = htmlBody;
        MessageId = messageId.Trim();
        InReplyTo = inReplyTo?.Trim();
        References = references?.Trim();
        InlineImagesJson = inlineImages is { Count: > 0 }
            ? JsonSerializer.Serialize(inlineImages)
            : null;
        Status = EmailOutboxStatus.Pending;
        Attempts = 0;
        NextAttemptAtUtc = dueAtUtc is { } due && due > createdAtUtc ? due : createdAtUtc;
        CreatedAt = createdAtUtc;
    }

    /// <summary>
    /// Builds an outbox row for a server-composed <see cref="EmailMessage"/> (deployment
    /// request approval/decision or team assignment). The message id is generated once here
    /// so retries keep the same Message-ID.
    /// </summary>
    public static EmailOutboxMessage FromEmailMessage(
        EmailMessage email,
        EmailOutboxKind kind,
        string messageId,
        DateTime createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(email);

        if (!kind.IsServerNotification())
            throw new ArgumentException("Only server notification kinds can be created from an email message.", nameof(kind));

        return new EmailOutboxMessage(
            deploymentTrackerId: null,
            kind,
            updateSeq: null,
            orderKey: 0,
            JoinAddresses(email.To),
            JoinAddresses(email.Cc),
            email.Subject,
            email.Html,
            messageId,
            inReplyTo: null,
            references: null,
            createdAtUtc);
    }

    private static string JoinAddresses(IEnumerable<string> addresses) =>
        string.Join(", ", addresses
            .Select(address => (address ?? string.Empty).Trim())
            .Where(address => address.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase));

    /// <summary>Points a still-pending mail at a new recipient list.</summary>
    public void RedirectTo(string toEmails, string? ccEmails)
    {
        if (Status != EmailOutboxStatus.Pending)
            return;

        ArgumentException.ThrowIfNullOrWhiteSpace(toEmails);

        var trimmedTo = toEmails.Trim();
        var trimmedCc = ccEmails?.Trim() ?? string.Empty;

        if (trimmedTo.Length == 0 && trimmedCc.Length == 0)
            throw new ArgumentException("At least one recipient address is required.", nameof(toEmails));

        if (trimmedTo.Length > EmailsMaxLength || trimmedCc.Length > EmailsMaxLength)
            throw new ArgumentException($"The address list cannot exceed {EmailsMaxLength} characters.", nameof(toEmails));

        ToEmails = trimmedTo;
        CcEmails = trimmedCc;
    }

    /// <summary>
    /// Rewrites a still-pending reminder after the schedule or the recipient list changed.
    /// The row is reused because one reminder is allowed per tracker.
    /// </summary>
    public void RescheduleReminder(
        DateTime dueAtUtc,
        string messageId,
        string toEmails,
        string ccEmails,
        string subject,
        string htmlBody)
    {
        if (Kind != EmailOutboxKind.Reminder || Status != EmailOutboxStatus.Pending)
            return;

        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(htmlBody);

        var trimmedTo = toEmails.Trim();
        var trimmedCc = ccEmails.Trim();

        if (trimmedTo.Length == 0 && trimmedCc.Length == 0)
            throw new ArgumentException("At least one recipient address is required.", nameof(toEmails));

        if (subject.Length > SubjectMaxLength)
            throw new ArgumentException($"The subject cannot exceed {SubjectMaxLength} characters.", nameof(subject));

        if (trimmedTo.Length > EmailsMaxLength || trimmedCc.Length > EmailsMaxLength)
            throw new ArgumentException($"The address list cannot exceed {EmailsMaxLength} characters.", nameof(toEmails));

        if (messageId.Length > MessageIdMaxLength)
            throw new ArgumentException($"The message id cannot exceed {MessageIdMaxLength} characters.", nameof(messageId));

        NextAttemptAtUtc = dueAtUtc;
        MessageId = messageId.Trim();
        ToEmails = trimmedTo;
        CcEmails = trimmedCc;
        Subject = subject.Trim();
        HtmlBody = htmlBody;
    }

    /// <summary>
    /// Stops a pending mail that is no longer relevant, for example the reminder of a
    /// deployment that started early. It is parked as Failed with the reason, because the
    /// status list has no dedicated cancelled state.
    /// </summary>
    public void Cancel(string reason, DateTime nowUtc)
    {
        if (Status != EmailOutboxStatus.Pending)
            return;

        Status = EmailOutboxStatus.Failed;
        LastError = string.IsNullOrWhiteSpace(reason)
            ? "Cancelled."
            : reason.Length <= LastErrorMaxLength ? reason : reason[..LastErrorMaxLength];
        NextAttemptAtUtc = nowUtc;
    }

    public void MarkSent(DateTime sentAtUtc)
    {
        Status = EmailOutboxStatus.Sent;
        SentAt = sentAtUtc;
        NextAttemptAtUtc = sentAtUtc;
        LastError = null;
    }

    /// <summary>
    /// Counts a failed attempt. The first four schedule a retry with exponential backoff;
    /// the fifth parks the row as Failed so a broken mail server cannot retry forever.
    /// </summary>
    public void RegisterFailure(string error, DateTime nowUtc)
    {
        Attempts++;

        LastError = string.IsNullOrWhiteSpace(error)
            ? "Sending failed."
            : error.Length <= LastErrorMaxLength ? error : error[..LastErrorMaxLength];

        if (Attempts >= MaxAttempts)
        {
            Status = EmailOutboxStatus.Failed;
            return;
        }

        NextAttemptAtUtc = nowUtc + Backoff[Math.Min(Attempts - 1, Backoff.Length - 1)];
    }

    /// <summary>The inline images queued with this mail, empty when there are none.</summary>
    public IReadOnlyList<EmailOutboxInlineImage> GetInlineImages()
    {
        if (string.IsNullOrWhiteSpace(InlineImagesJson))
            return [];

        return JsonSerializer.Deserialize<List<EmailOutboxInlineImage>>(InlineImagesJson) ?? [];
    }

    /// <summary>Delay that follows the given attempt number, for tests and diagnostics.</summary>
    public static TimeSpan DelayAfterAttempt(int attempt) =>
        Backoff[Math.Clamp(attempt - 1, 0, Backoff.Length - 1)];
}
