using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Deployments.Dto;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Deployments.Commands.ExplainDeploymentFailure;

internal sealed class ExplainDeploymentFailureCommandHandler(
    IDeploymentRepository deploymentRepository,
    IAiInsightRepository insightRepository,
    IFailureTriageQueue queue,
    IUnitOfWork unitOfWork) : IRequestHandler<ExplainDeploymentFailureCommand, DeploymentTriageDto>
{
    public async Task<DeploymentTriageDto> Handle(
        ExplainDeploymentFailureCommand request,
        CancellationToken cancellationToken)
    {
        var deployment = await deploymentRepository.GetByIdAsync(request.DeploymentId, cancellationToken)
            ?? throw new NotFoundException("Deployment", request.DeploymentId);

        if (deployment.Status != DeploymentStatus.Failed)
            throw new ValidationException(nameof(request.DeploymentId), "Only a failed deployment can be explained.");

        var pending = await insightRepository.GetPendingAsync(
            ExplainDeploymentFailureCommand.EntityType,
            deployment.Id,
            ExplainDeploymentFailureCommand.Kind,
            cancellationToken);

        // One run at a time per deployment: return the open insight instead of starting another.
        if (pending is not null)
            return DeploymentTriageDtoFactory.From(pending);

        var insight = new AiInsight(
            ExplainDeploymentFailureCommand.EntityType,
            deployment.Id,
            ExplainDeploymentFailureCommand.Kind,
            ExplainDeploymentFailureCommand.PromptVersion);

        insightRepository.Add(insight);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await queue.EnqueueAsync(insight.Id, cancellationToken);

        return DeploymentTriageDtoFactory.From(insight);
    }
}
