using MediatR;
using ReleaseForge.Application.Deployments.Commands.ExplainDeploymentFailure;
using ReleaseForge.Application.Deployments.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Deployments.Queries.GetDeploymentTriage;

internal sealed class GetDeploymentTriageQueryHandler(IAiInsightRepository insightRepository)
    : IRequestHandler<GetDeploymentTriageQuery, DeploymentTriageDto?>
{
    public async Task<DeploymentTriageDto?> Handle(
        GetDeploymentTriageQuery request,
        CancellationToken cancellationToken)
    {
        var insight = await insightRepository.GetLatestAsync(
            ExplainDeploymentFailureCommand.EntityType,
            request.DeploymentId,
            ExplainDeploymentFailureCommand.Kind,
            cancellationToken);

        return insight is null ? null : DeploymentTriageDtoFactory.From(insight);
    }
}
