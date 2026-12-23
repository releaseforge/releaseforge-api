namespace ReleaseForge.Application.Ports;

/// <summary>Hands a pending insight to the background worker.</summary>
public interface IFailureTriageQueue
{
    ValueTask EnqueueAsync(Guid insightId, CancellationToken cancellationToken = default);
}
