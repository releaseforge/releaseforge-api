using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Ports;

public interface IDeploymentRepository
{
    Task<Deployment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<Deployment>> GetByReleaseIdAsync(Guid releaseId, CancellationToken cancellationToken = default);
    Task<List<Deployment>> GetByServiceIdAsync(Guid serviceId, CancellationToken cancellationToken = default);
    Task<List<Deployment>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default);
    Task<List<Deployment>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Deployment?> GetLatestSucceededAsync(Guid serviceId, Guid environmentId, CancellationToken cancellationToken = default);
    void Add(Deployment deployment);
    void Update(Deployment deployment);
    void Delete(Deployment deployment);
}
