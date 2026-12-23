using ReleaseForge.Domain.Common;

namespace ReleaseForge.Domain.Entities;

public class DeploymentContributor
{
    public Guid UserId { get; set; }
    public string Role { get; set; } = "Developer";
}

/// <summary>
/// A deployment approval request for selected services of a release going to
/// one environment. Approval queues one pending deployment per service.
/// </summary>
public class DeploymentRequest
{
    public Guid Id { get; private set; }
    public Guid ProductId { get; private set; }
    public Guid ReleaseId { get; private set; }
    public Guid EnvironmentId { get; private set; }
    public List<Guid> ServiceIds { get; private set; } = [];
    public string Status { get; private set; } = "PendingApproval";
    public string DeploymentType { get; private set; } = "Application";
    public List<string> Technologies { get; private set; } = [];
    public List<DeploymentContributor> Contributors { get; private set; } = [];
    public List<string> PreflightChecks { get; private set; } = [];
    public string NotesHtml { get; private set; } = string.Empty;
    public Guid? DevOpsOwnerId { get; private set; }
    public List<Guid> ApproverIds { get; private set; } = [];
    public List<Guid> NotifyUserIds { get; private set; } = [];
    public Guid RequestedById { get; private set; }
    public DateTime? ScheduledAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? DecidedAt { get; private set; }
    public Guid? DecidedById { get; private set; }
    public string? DecisionNote { get; private set; }

    /// <summary>
    /// PostgreSQL <c>xmin</c> concurrency token. Two operators approving the same request at
    /// the same time both read PendingApproval; the first save wins, the second fails with a
    /// concurrency exception instead of queueing the deployments twice.
    /// </summary>
    public uint RowVersion { get; private set; }

    private DeploymentRequest() { }

    public DeploymentRequest(
        Guid productId,
        Guid releaseId,
        Guid environmentId,
        List<Guid> serviceIds,
        string deploymentType,
        List<string> technologies,
        List<DeploymentContributor> contributors,
        List<string> preflightChecks,
        string notesHtml,
        Guid? devOpsOwnerId,
        List<Guid> approverIds,
        List<Guid> notifyUserIds,
        Guid requestedById,
        DateTime? scheduledAt)
    {
        Id = Guid.NewGuid();
        ProductId = productId;
        ReleaseId = releaseId;
        EnvironmentId = environmentId;
        ServiceIds = serviceIds.Distinct().ToList();
        DeploymentType = string.IsNullOrWhiteSpace(deploymentType) ? "Application" : deploymentType;
        Technologies = technologies.Distinct().ToList();
        Contributors = contributors;
        PreflightChecks = preflightChecks.Distinct().ToList();
        NotesHtml = notesHtml ?? string.Empty;
        DevOpsOwnerId = devOpsOwnerId;
        ApproverIds = approverIds.Distinct().ToList();
        NotifyUserIds = notifyUserIds.Distinct().ToList();
        RequestedById = requestedById;
        ScheduledAt = scheduledAt;
        CreatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Replaces the notes with their sanitized form during the idempotent storage backfill.
    /// Returns false when the value is unchanged.
    /// </summary>
    public bool ApplySanitizedNotes(string? sanitizedHtml)
    {
        var next = sanitizedHtml ?? string.Empty;
        if (string.Equals(NotesHtml, next, StringComparison.Ordinal))
            return false;

        NotesHtml = next;
        return true;
    }

    /// <summary>
    /// Records the decision. Only a listed approver, or an administrator, may decide; and the
    /// requester can never decide their own request, even as an administrator.
    /// </summary>
    public void Decide(Guid decidedById, string status, string? note, bool isAdmin = false)
    {
        if (Status != "PendingApproval")
            throw new InvalidOperationException("This request has already been decided.");

        if (status is not ("Approved" or "Rejected"))
            throw new ArgumentException("Decision must be Approved or Rejected.", nameof(status));

        if (decidedById == Guid.Empty)
            throw new ArgumentException("The deciding user is required.", nameof(decidedById));

        if (decidedById == RequestedById)
            throw new ForbiddenException("The requester cannot decide their own deployment request.");

        if (!isAdmin && !ApproverIds.Contains(decidedById))
            throw new ForbiddenException("Only a listed approver can decide this deployment request.");

        Status = status;
        DecidedById = decidedById;
        DecidedAt = DateTime.UtcNow;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
