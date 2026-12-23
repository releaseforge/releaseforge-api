using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Ports;

public interface IServiceRepository
{
    Task<Service?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<Service>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default);
    void Add(Service service);
    void Update(Service service);
    void Delete(Service service);
}
