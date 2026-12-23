using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Ports;

public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Product?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<List<Product>> GetAllAsync(CancellationToken cancellationToken = default);
    void Add(Product product);
    void Update(Product product);
    void Delete(Product product);
}
