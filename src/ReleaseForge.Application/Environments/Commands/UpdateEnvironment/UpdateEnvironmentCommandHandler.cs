using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Environments.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Environments.Commands.UpdateEnvironment;

internal sealed class UpdateEnvironmentCommandHandler(
    IEnvironmentRepository environmentRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<UpdateEnvironmentCommand, EnvironmentDto>
{
    public async Task<EnvironmentDto> Handle(UpdateEnvironmentCommand request, CancellationToken cancellationToken)
    {
        var environment = await environmentRepository.GetByIdAsync(
            request.ProductId, request.Id, cancellationToken)
            ?? throw new NotFoundException("Environment", request.Id);

        environment.SetName(request.Name);
        environment.SetSortOrder(request.SortOrder);

        environmentRepository.Update(environment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new EnvironmentDto(
            environment.Id,
            environment.ProductId,
            environment.Name,
            environment.Slug,
            environment.SortOrder);
    }
}
