using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Deployments.Dto;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Deployments.Commands.CreateDeployment;

internal sealed class CreateDeploymentCommandHandler(
    IServiceRepository serviceRepository,
    IReleaseRepository releaseRepository,
    IEnvironmentRepository environmentRepository,
    IDeploymentRepository deploymentRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateDeploymentCommand, DeploymentDto>
{
    public async Task<DeploymentDto> Handle(CreateDeploymentCommand request, CancellationToken cancellationToken)
    {
        var service = await serviceRepository.GetByIdAsync(request.ServiceId, cancellationToken)
            ?? throw new NotFoundException("Service", request.ServiceId);

        var environment = await environmentRepository.GetByIdAsync(
            service.ProductId, request.EnvironmentId, cancellationToken)
            ?? throw new NotFoundException("Environment", request.EnvironmentId);

        var version = await ResolveVersionAsync(request, service, cancellationToken);

        var deployment = new Deployment(service.Id, request.ReleaseId, environment.Id, version);

        deploymentRepository.Add(deployment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return DeploymentDtoFactory.From(deployment);
    }

    private async Task<string> ResolveVersionAsync(
        CreateDeploymentCommand request,
        Service service,
        CancellationToken cancellationToken)
    {
        if (request.ReleaseId is not { } releaseId)
        {
            if (string.IsNullOrWhiteSpace(request.Version))
            {
                throw new ValidationException(
                    nameof(request.Version),
                    "A version is required when the deployment is not part of a release.");
            }

            return request.Version.Trim();
        }

        var release = await releaseRepository.GetByIdAsync(service.ProductId, releaseId, cancellationToken)
            ?? throw new NotFoundException("Release", releaseId);

        return release.VersionFor(service.Id)
            ?? throw new ValidationException(
                nameof(request.ReleaseId),
                $"Service {service.Name} is not part of release {release.Version}.");
    }
}
