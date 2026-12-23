using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Infrastructure.Persistence.Repositories;

internal sealed class ServiceRepository(AppDbContext context) : IServiceRepository
{
    public async Task<Service?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await context.Services
            .Include(s => s.Members)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<List<Service>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        return await context.Services
            .Include(s => s.Members)
            .Where(s => s.ProductId == productId)
            .OrderBy(s => s.Name)
            .ToListAsync(cancellationToken);
    }

    public void Add(Service service)
    {
        context.Services.Add(service);
    }

    public void Update(Service service)
    {
        context.Services.Update(service);
    }

    public void Delete(Service service)
    {
        context.Services.Remove(service);
    }
}
