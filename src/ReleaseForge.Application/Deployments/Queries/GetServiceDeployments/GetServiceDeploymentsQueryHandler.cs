using MediatR;
using ReleaseForge.Application.Deployments.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Deployments.Queries.GetServiceDeployments;

internal sealed class GetServiceDeploymentsQueryHandler(
    IDeploymentRepository deploymentRepository) : IRequestHandler<GetServiceDeploymentsQuery, List<DeploymentDto>>
{
    public async Task<List<DeploymentDto>> Handle(GetServiceDeploymentsQuery request, CancellationToken cancellationToken)
    {
        var deployments = await deploymentRepository.GetByServiceIdAsync(request.ServiceId, cancellationToken);

        return deployments.Select(DeploymentDtoFactory.From).ToList();
    }
}
