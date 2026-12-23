using MediatR;
using ReleaseForge.Application.DeploymentRequests.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentRequests.Queries.GetDeploymentRequests;

internal sealed class GetDeploymentRequestsQueryHandler(
    IDeploymentRequestRepository deploymentRequestRepository)
    : IRequestHandler<GetDeploymentRequestsQuery, List<DeploymentRequestDto>>
{
    public async Task<List<DeploymentRequestDto>> Handle(
        GetDeploymentRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var requests = await deploymentRequestRepository.GetByProductIdAsync(
            request.ProductId,
            request.ReleaseId,
            cancellationToken);

        return requests.Select(DeploymentRequestDtoFactory.From).ToList();
    }
}

internal sealed class GetAllDeploymentRequestsQueryHandler(
    IDeploymentRequestRepository deploymentRequestRepository)
    : IRequestHandler<GetAllDeploymentRequestsQuery, List<DeploymentRequestDto>>
{
    public async Task<List<DeploymentRequestDto>> Handle(
        GetAllDeploymentRequestsQuery request,
        CancellationToken cancellationToken)
    {
        var requests = await deploymentRequestRepository.GetAllAsync(request.ProductId, cancellationToken);
        return requests.Select(DeploymentRequestDtoFactory.From).ToList();
    }
}
