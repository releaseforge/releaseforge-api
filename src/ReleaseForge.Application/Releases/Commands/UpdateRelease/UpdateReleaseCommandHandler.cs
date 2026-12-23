using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Commands.UpdateRelease;

internal sealed class UpdateReleaseCommandHandler(
    IReleaseRepository releaseRepository,
    IServiceRepository serviceRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateReleaseCommand, ReleaseDto>
{
    public async Task<ReleaseDto> Handle(UpdateReleaseCommand request, CancellationToken cancellationToken)
    {
        var release = await releaseRepository.GetByIdAsync(request.ProductId, request.Id, cancellationToken)
            ?? throw new NotFoundException("Release", request.Id);

        release.SetVersion(request.Version);
        release.SetTitle(request.Title);
        release.SetDescription(request.Description);

        if (request.Items is not null)
        {
            var productServices = await serviceRepository.GetByProductIdAsync(request.ProductId, cancellationToken);
            var serviceIds = productServices.Select(service => service.Id).ToHashSet();

            var unknownService = request.Items.FirstOrDefault(item => !serviceIds.Contains(item.ServiceId));
            if (unknownService is not null)
            {
                throw new ValidationException(
                    nameof(request.Items),
                    $"Service {unknownService.ServiceId} does not belong to this product.");
            }

            foreach (var item in request.Items)
            {
                release.AddItem(item.ServiceId, item.Version);
            }
        }

        releaseRepository.Update(release);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ReleaseDtoFactory.From(release);
    }
}
