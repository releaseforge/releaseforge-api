using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Services.Commands.DeleteService;

internal sealed class DeleteServiceCommandHandler(
    IServiceRepository serviceRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<DeleteServiceCommand>
{
    public async Task Handle(DeleteServiceCommand request, CancellationToken cancellationToken)
    {
        var service = await serviceRepository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("Service", request.Id);

        if (service.ProductId != request.ProductId)
            throw new NotFoundException("Service", request.Id);

        serviceRepository.Delete(service);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
