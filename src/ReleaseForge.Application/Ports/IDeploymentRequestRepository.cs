using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Ports;

public interface IDeploymentRequestRepository
{
    Task<DeploymentRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<DeploymentRequest>> GetByProductIdAsync(Guid productId, Guid? releaseId = null, CancellationToken cancellationToken = default);
    Task<List<DeploymentRequest>> GetAllAsync(Guid? productId = null, CancellationToken cancellationToken = default);
    void Add(DeploymentRequest request);
    void Update(DeploymentRequest request);
}

public interface IEmailRepository
{
    Task<List<EmailMessage>> GetAllAsync(Guid? productId = null, CancellationToken cancellationToken = default);
    void Add(EmailMessage email);
}
