using MediatR;
using ReleaseForge.Application.Deployments.Dto;

namespace ReleaseForge.Application.Deployments.Commands.ExplainDeploymentFailure;

public sealed record ExplainDeploymentFailureCommand(Guid DeploymentId) : IRequest<DeploymentTriageDto>
{
    public const string EntityType = "Deployment";
    public const string Kind = "FailureTriage";
    public const int PromptVersion = 1;
}
