using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Ports;

public interface IAiInsightRepository
{
    Task<AiInsight?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AiInsight?> GetLatestAsync(string entityType, Guid entityId, string kind, CancellationToken cancellationToken = default);
    Task<AiInsight?> GetPendingAsync(string entityType, Guid entityId, string kind, CancellationToken cancellationToken = default);
    void Add(AiInsight insight);
    void Update(AiInsight insight);
}
