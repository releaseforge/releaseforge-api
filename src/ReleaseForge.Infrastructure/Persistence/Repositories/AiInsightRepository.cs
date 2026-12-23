using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Infrastructure.Persistence.Repositories;

internal sealed class AiInsightRepository(AppDbContext context) : IAiInsightRepository
{
    public async Task<AiInsight?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.AiInsights.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
    }

    public async Task<AiInsight?> GetLatestAsync(
        string entityType,
        Guid entityId,
        string kind,
        CancellationToken cancellationToken = default)
    {
        return await context.AiInsights
            .Where(i => i.EntityType == entityType && i.EntityId == entityId && i.Kind == kind)
            .OrderByDescending(i => i.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AiInsight?> GetPendingAsync(
        string entityType,
        Guid entityId,
        string kind,
        CancellationToken cancellationToken = default)
    {
        return await context.AiInsights
            .Where(i => i.EntityType == entityType &&
                        i.EntityId == entityId &&
                        i.Kind == kind &&
                        i.Status == AiInsightStatus.Pending)
            .OrderByDescending(i => i.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(AiInsight insight)
    {
        context.AiInsights.Add(insight);
    }

    public void Update(AiInsight insight)
    {
        context.AiInsights.Update(insight);
    }
}
