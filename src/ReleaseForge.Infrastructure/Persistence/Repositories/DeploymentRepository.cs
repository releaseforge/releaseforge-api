using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Infrastructure.Persistence.Repositories;

internal sealed class DeploymentRepository(AppDbContext context) : IDeploymentRepository
{
    public async Task<Deployment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Deployments
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);
    }

    public async Task<List<Deployment>> GetByReleaseIdAsync(Guid releaseId, CancellationToken cancellationToken = default)
    {
        return await context.Deployments
            .Where(d => d.ReleaseId == releaseId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Deployment>> GetByServiceIdAsync(Guid serviceId, CancellationToken cancellationToken = default)
    {
        return await context.Deployments
            .Where(d => d.ServiceId == serviceId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Deployment>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        return await context.Deployments
            .Where(d => context.Services.Any(s => s.Id == d.ServiceId && s.ProductId == productId))
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Deployment>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await context.Deployments
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<Deployment?> GetLatestSucceededAsync(
        Guid serviceId,
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        return await context.Deployments
            .Where(d => d.ServiceId == serviceId &&
                        d.EnvironmentId == environmentId &&
                        d.Status == DeploymentStatus.Succeeded)
            .OrderByDescending(d => d.CompletedAt ?? d.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public void Add(Deployment deployment)
    {
        context.Deployments.Add(deployment);
    }

    public void Update(Deployment deployment)
    {
        context.Deployments.Update(deployment);
    }

    public void Delete(Deployment deployment)
    {
        context.Deployments.Remove(deployment);
    }
}
