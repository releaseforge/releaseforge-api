using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Deployments.Dto;

internal static class DeploymentDtoFactory
{
    public static DeploymentDto From(Deployment deployment) => new(
        deployment.Id,
        deployment.ServiceId,
        deployment.ReleaseId,
        deployment.EnvironmentId,
        deployment.Version,
        deployment.Status.ToString(),
        deployment.CreatedAt,
        deployment.StartedAt,
        deployment.CompletedAt);
}
