using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Environments.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Environments.Commands.CreateEnvironment;

internal sealed class CreateEnvironmentCommandHandler(
    IProductRepository productRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateEnvironmentCommand, EnvironmentDto>
{
    public async Task<EnvironmentDto> Handle(CreateEnvironmentCommand request, CancellationToken cancellationToken)
    {
        var product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken)
            ?? throw new NotFoundException("Product", request.ProductId);

        var environment = product.CreateEnvironment(request.Name);

        productRepository.Update(product);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new EnvironmentDto(
            environment.Id,
            environment.ProductId,
            environment.Name,
            environment.Slug,
            environment.SortOrder);
    }
}
