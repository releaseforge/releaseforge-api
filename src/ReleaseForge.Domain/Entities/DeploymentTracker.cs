using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Domain.Entities;

/// <summary>
/// One tracked deployment. DevOps, QA and Dev post timestamped updates against it;
/// every update is emailed into a single mail thread rooted at the first update mail.
/// </summary>
public class DeploymentTracker
{
    public const int NameMaxLength = 200;
    public const int EnvironmentMaxLength = 100;
    public const int ThreadMessageIdMaxLength = 300;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Environment { get; private set; } = string.Empty;
    public DateTime ScheduledAtUtc { get; private set; }
    public DateTime? StartedAtUtc { get; private set; }
    public DateTime? EndedAtUtc { get; private set; }
    public DeploymentTrackerStatus Status { get; private set; }

    /// <summary>Message-ID of the first mail of the thread. Later mails reply to it.</summary>
    public string? ThreadRootMessageId { get; private set; }

    public Guid CreatedBy { get; private set; }
    public DateTime CreatedAt { get; private set; }

    /// <summary>PostgreSQL <c>xmin</c> concurrency token.</summary>
    public uint RowVersion { get; private set; }

    private readonly List<DeploymentTrackerRecipient> _recipients = [];
    public IReadOnlyCollection<DeploymentTrackerRecipient> Recipients => _recipients.AsReadOnly();

    private readonly List<DeploymentTrackerUpdate> _updates = [];
    public IReadOnlyCollection<DeploymentTrackerUpdate> Updates => _updates.AsReadOnly();

    private DeploymentTracker() { }

    public DeploymentTracker(
        string name,
        string? description,
        string environment,
        DateTime scheduledAtUtc,
        Guid createdBy,
        IEnumerable<(string Email, DeploymentRecipientType Type)> recipients)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(environment);

        if (createdBy == Guid.Empty)
            throw new ArgumentException("Created by is required.", nameof(createdBy));

        var trimmedName = name.Trim();
        if (trimmedName.Length > NameMaxLength)
            throw new ArgumentException($"The name cannot exceed {NameMaxLength} characters.", nameof(name));

        var trimmedEnvironment = environment.Trim();
        if (trimmedEnvironment.Length > EnvironmentMaxLength)
            throw new ArgumentException(
                $"The environment cannot exceed {EnvironmentMaxLength} characters.", nameof(environment));

        var recipientList = recipients.ToList();
        if (recipientList.Count == 0)
            throw new ArgumentException("At least one recipient is required.", nameof(recipients));

        Id = Guid.NewGuid();
        Name = trimmedName;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Environment = trimmedEnvironment;
        ScheduledAtUtc = ToUtc(scheduledAtUtc);
        Status = DeploymentTrackerStatus.Scheduled;
        CreatedBy = createdBy;
        CreatedAt = DateTime.UtcNow;

        foreach (var (email, type) in recipientList)
            AddRecipient(email, type);
    }

    /// <summary>Replaces the recipient list. Used when a deployment is still scheduled.</summary>
    public void ReplaceRecipients(IEnumerable<(string Email, DeploymentRecipientType Type)> recipients)
    {
        if (Status != DeploymentTrackerStatus.Scheduled)
            throw new InvalidOperationException("Recipients can only change while the deployment is scheduled.");

        var recipientList = recipients.ToList();
        if (recipientList.Count == 0)
            throw new ArgumentException("At least one recipient is required.", nameof(recipients));

        _recipients.Clear();

        foreach (var (email, type) in recipientList)
            AddRecipient(email, type);
    }

    public void SetThreadRootMessageId(string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        var trimmed = messageId.Trim();
        if (trimmed.Length > ThreadMessageIdMaxLength)
            throw new ArgumentException(
                $"The message id cannot exceed {ThreadMessageIdMaxLength} characters.", nameof(messageId));

        if (ThreadRootMessageId is not null && ThreadRootMessageId != trimmed)
            throw new InvalidOperationException("The mail thread of this deployment is already established.");

        ThreadRootMessageId = trimmed;
    }

    /// <summary>Moves the planned start while the deployment is still scheduled.</summary>
    public void Reschedule(DateTime scheduledAtUtc)
    {
        if (Status != DeploymentTrackerStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled deployment can be rescheduled.");

        ScheduledAtUtc = ToUtc(scheduledAtUtc);
    }

    public void Start()
    {
        if (Status != DeploymentTrackerStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled deployment can be started.");

        Status = DeploymentTrackerStatus.InProgress;
        StartedAtUtc = DateTime.UtcNow;
    }

    public void Close(DeploymentTrackerStatus status)
    {
        if (Status != DeploymentTrackerStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress deployment can be closed.");

        if (status is not (DeploymentTrackerStatus.Success or DeploymentTrackerStatus.Failed or DeploymentTrackerStatus.RolledBack))
            throw new ArgumentException(
                "A deployment closes as Success, Failed or RolledBack.", nameof(status));

        Status = status;
        EndedAtUtc = DateTime.UtcNow;
    }

    /// <summary>Adds the next update. The caller supplies the sequence, which starts at 1.</summary>
    public DeploymentTrackerUpdate AddUpdate(
        int seq,
        DateTime timeUtc,
        string updatedBy,
        Guid updatedByUserId,
        DeploymentUpdateAuthorRole updatedByRole,
        string? component,
        DeploymentUpdateStatus status,
        string summary,
        string? detailsHtml,
        string? notes)
    {
        if (Status != DeploymentTrackerStatus.InProgress)
            throw new InvalidOperationException("Updates can only be added while the deployment is in progress.");

        if (seq < 1)
            throw new ArgumentException("The update sequence starts at 1.", nameof(seq));

        var update = new DeploymentTrackerUpdate(
            Id, seq, timeUtc, updatedBy, updatedByUserId, updatedByRole, component, status, summary, detailsHtml, notes);

        _updates.Add(update);
        return update;
    }

    /// <summary>Adds a recipient, ignoring a duplicate address. Returns the stored recipient.</summary>
    public DeploymentTrackerRecipient AddRecipient(string email, DeploymentRecipientType type)
    {
        EnsureRecipientsEditable();

        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        var trimmed = email.Trim().ToLowerInvariant();

        var existing = _recipients.Find(r => r.Email == trimmed);
        if (existing is not null)
            return existing;

        var recipient = new DeploymentTrackerRecipient(Id, trimmed, type);
        _recipients.Add(recipient);
        return recipient;
    }

    /// <summary>Removes a recipient by id. The last recipient cannot be removed.</summary>
    public void RemoveRecipient(Guid recipientId)
    {
        EnsureRecipientsEditable();

        var recipient = _recipients.Find(r => r.Id == recipientId)
            ?? throw new InvalidOperationException("The recipient is not part of this deployment.");

        if (_recipients.Count == 1)
            throw new InvalidOperationException("A deployment needs at least one recipient.");

        _recipients.Remove(recipient);
    }

    private void EnsureRecipientsEditable()
    {
        if (Status is DeploymentTrackerStatus.Success or DeploymentTrackerStatus.Failed
            or DeploymentTrackerStatus.RolledBack)
        {
            throw new InvalidOperationException("Recipients cannot change after the deployment has ended.");
        }
    }

    /// <summary>Treats unspecified times as UTC; local times are converted.</summary>
    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
