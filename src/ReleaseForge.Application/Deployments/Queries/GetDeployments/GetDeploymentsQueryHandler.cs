using MediatR;
using ReleaseForge.Application.Deployments.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Deployments.Queries.GetDeployments;

internal sealed class GetDeploymentsQueryHandler(
    IDeploymentRepository deploymentRepository) : IRequestHandler<GetDeploymentsQuery, List<DeploymentDto>>
{
    public async Task<List<DeploymentDto>> Handle(GetDeploymentsQuery request, CancellationToken cancellationToken)
    {
        var deployments = request.ProductId is { } productId
            ? await deploymentRepository.GetByProductIdAsync(productId, cancellationToken)
            : await deploymentRepository.GetAllAsync(cancellationToken);

        return deployments.Select(DeploymentDtoFactory.From).ToList();
    }
}
