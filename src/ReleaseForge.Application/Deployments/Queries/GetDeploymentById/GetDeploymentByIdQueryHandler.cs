using MediatR;
using ReleaseForge.Application.Deployments.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Deployments.Queries.GetDeploymentById;

internal sealed class GetDeploymentByIdQueryHandler(
    IDeploymentRepository deploymentRepository) : IRequestHandler<GetDeploymentByIdQuery, DeploymentDto?>
{
    public async Task<DeploymentDto?> Handle(GetDeploymentByIdQuery request, CancellationToken cancellationToken)
    {
        var deployment = await deploymentRepository.GetByIdAsync(request.Id, cancellationToken);

        return deployment is null ? null : DeploymentDtoFactory.From(deployment);
    }
}
