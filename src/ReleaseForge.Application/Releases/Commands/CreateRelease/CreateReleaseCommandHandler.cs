using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Commands.CreateRelease;

internal sealed class CreateReleaseCommandHandler(
    IProductRepository productRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateReleaseCommand, ReleaseDto>
{
    public async Task<ReleaseDto> Handle(CreateReleaseCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException("Product", request.ProductId);

        if (product.Releases.Any(release =>
                string.Equals(release.Version, request.Version, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ValidationException(
                nameof(request.Version),
                $"Version {request.Version} already exists for {product.Name}.");
        }

        var serviceIds = product.Services.Select(service => service.Id).ToHashSet();
        var unknownService = request.Items.FirstOrDefault(item => !serviceIds.Contains(item.ServiceId));
        if (unknownService is not null)
        {
            throw new ValidationException(
                nameof(request.Items),
                $"Service {unknownService.ServiceId} does not belong to {product.Name}.");
        }

        var release = product.CreateRelease(request.Version, request.Title, request.Description);
        foreach (var item in request.Items)
        {
            release.AddItem(item.ServiceId, item.Version);
        }

        productRepository.Update(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ReleaseDtoFactory.From(release);
    }
}
