using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Ports;

public interface IEnvironmentRepository
{
    Task<DeploymentEnvironment?> GetByIdAsync(Guid productId, Guid id, CancellationToken cancellationToken = default);
    Task<List<DeploymentEnvironment>> GetByProductIdAsync(Guid productId, CancellationToken cancellationToken = default);
    void Add(DeploymentEnvironment environment);
    void Update(DeploymentEnvironment environment);
    void Delete(DeploymentEnvironment environment);
}
