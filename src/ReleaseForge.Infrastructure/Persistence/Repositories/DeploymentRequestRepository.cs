using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Repositories;

internal sealed class DeploymentRequestRepository(AppDbContext context) : IDeploymentRequestRepository
{
    public async Task<DeploymentRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.DeploymentRequests
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    public async Task<List<DeploymentRequest>> GetByProductIdAsync(
        Guid productId,
        Guid? releaseId = null,
        CancellationToken cancellationToken = default)
    {
        var query = context.DeploymentRequests.Where(r => r.ProductId == productId);

        if (releaseId is not null)
            query = query.Where(r => r.ReleaseId == releaseId);

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<DeploymentRequest>> GetAllAsync(
        Guid? productId = null,
        CancellationToken cancellationToken = default)
    {
        var query = context.DeploymentRequests.AsQueryable();

        if (productId is not null)
            query = query.Where(r => r.ProductId == productId);

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public void Add(DeploymentRequest request)
    {
        context.DeploymentRequests.Add(request);
    }

    public void Update(DeploymentRequest request)
    {
        context.DeploymentRequests.Update(request);
    }
}

internal sealed class EmailRepository(AppDbContext context) : IEmailRepository
{
    public async Task<List<EmailMessage>> GetAllAsync(
        Guid? productId = null,
        CancellationToken cancellationToken = default)
    {
        var query = context.Emails.AsQueryable();

        if (productId is not null)
            query = query.Where(e => e.ProductId == productId);

        return await query
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public void Add(EmailMessage email)
    {
        context.Emails.Add(email);
    }
}
