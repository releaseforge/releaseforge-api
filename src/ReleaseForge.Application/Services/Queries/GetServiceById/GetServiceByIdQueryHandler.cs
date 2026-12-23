using MediatR;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Services.Dto;

namespace ReleaseForge.Application.Services.Queries.GetServiceById;

internal sealed class GetServiceByIdQueryHandler(
    IServiceRepository serviceRepository) : IRequestHandler<GetServiceByIdQuery, ServiceDto?>
{
    public async Task<ServiceDto?> Handle(GetServiceByIdQuery request, CancellationToken cancellationToken)
    {
        var service = await serviceRepository.GetByIdAsync(request.Id, cancellationToken);

        if (service is null || service.ProductId != request.ProductId)
            return null;

        return ServiceDtoFactory.From(service);
    }
}
