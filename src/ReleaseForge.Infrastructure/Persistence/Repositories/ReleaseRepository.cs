using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Repositories;

internal sealed class ReleaseRepository(AppDbContext context) : IReleaseRepository
{
    public async Task<Release?> GetByIdAsync(Guid productId, Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Releases
            .Include(r => r.Items)
            .FirstOrDefaultAsync(r => r.Id == id && r.ProductId == productId, cancellationToken);
    }

    public async Task<List<Release>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        return await context.Releases
            .Include(r => r.Items)
            .Where(r => r.ProductId == productId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public void Add(Release release)
    {
        context.Releases.Add(release);
    }

    public void Update(Release release)
    {
        context.Releases.Update(release);
    }

    public void Delete(Release release)
    {
        context.Releases.Remove(release);
    }
}
