using ReleaseForge.Domain.Common;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Domain.Entities;

/// <summary>
/// One stored AI answer about a domain entity, e.g. a failure triage of a deployment.
/// The payload is JSON so a new insight kind does not need a schema change.
/// </summary>
public class AiInsight
{
    public Guid Id { get; private set; }
    public string EntityType { get; private set; } = string.Empty;
    public Guid EntityId { get; private set; }
    public string Kind { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public string Model { get; private set; } = string.Empty;
    public int PromptVersion { get; private set; }
    public AiInsightStatus Status { get; private set; }
    public string? Error { get; private set; }
    public DateTime CreatedAt { get; private set; }

    private AiInsight() { }

    public AiInsight(string entityType, Guid entityId, string kind, int promptVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);

        if (entityId == Guid.Empty)
            throw new ArgumentException("Entity id is required.", nameof(entityId));

        Id = Guid.NewGuid();
        EntityType = entityType;
        EntityId = entityId;
        Kind = kind;
        PromptVersion = promptVersion;
        Status = AiInsightStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    public void MarkReady(string payloadJson, string model)
    {
        if (Status != AiInsightStatus.Pending)
            throw new InvalidOperationException("Only pending insights can be completed.");

        ArgumentException.ThrowIfNullOrWhiteSpace(payloadJson);

        PayloadJson = payloadJson;
        Model = model;
        Error = null;
        Status = AiInsightStatus.Ready;
    }

    /// <summary>
    /// Re-runs the stored triage output and error through the secret redactor during the
    /// startup backfill. Returns false when nothing changed.
    /// </summary>
    public bool ApplyRedaction()
    {
        var nextPayload = SecretRedactor.RedactJson(PayloadJson);
        var nextError = Error is null ? null : SecretRedactor.RedactText(Error);

        if (string.Equals(PayloadJson, nextPayload, StringComparison.Ordinal) &&
            string.Equals(Error, nextError, StringComparison.Ordinal))
            return false;

        PayloadJson = nextPayload;
        Error = nextError;
        return true;
    }

    public void MarkFailed(string error, string model)
    {
        if (Status != AiInsightStatus.Pending)
            throw new InvalidOperationException("Only pending insights can be completed.");

        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        Error = error;
        Model = model;
        Status = AiInsightStatus.Failed;
    }
}
