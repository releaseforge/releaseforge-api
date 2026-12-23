using MediatR;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Services.Dto;

namespace ReleaseForge.Application.Services.Queries.GetService;

internal sealed class GetServiceQueryHandler(
    IServiceRepository serviceRepository) : IRequestHandler<GetServiceQuery, ServiceDto?>
{
    public async Task<ServiceDto?> Handle(GetServiceQuery request, CancellationToken cancellationToken)
    {
        var service = await serviceRepository.GetByIdAsync(request.Id, cancellationToken);
        return service is null ? null : ServiceDtoFactory.From(service);
    }
}
