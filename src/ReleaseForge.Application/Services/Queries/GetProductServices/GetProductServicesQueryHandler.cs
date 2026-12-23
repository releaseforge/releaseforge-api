using MediatR;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Services.Dto;

namespace ReleaseForge.Application.Services.Queries.GetProductServices;

internal sealed class GetProductServicesQueryHandler(
    IServiceRepository serviceRepository) : IRequestHandler<GetProductServicesQuery, List<ServiceDto>>
{
    public async Task<List<ServiceDto>> Handle(GetProductServicesQuery request, CancellationToken cancellationToken)
    {
        var services = await serviceRepository.GetByProductIdAsync(request.ProductId, cancellationToken);

        return services.Select(ServiceDtoFactory.From).ToList();
    }
}
