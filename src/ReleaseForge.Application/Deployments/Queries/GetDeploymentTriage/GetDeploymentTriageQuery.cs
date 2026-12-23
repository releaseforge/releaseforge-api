using MediatR;
using ReleaseForge.Application.Deployments.Dto;

namespace ReleaseForge.Application.Deployments.Queries.GetDeploymentTriage;

public sealed record GetDeploymentTriageQuery(Guid DeploymentId) : IRequest<DeploymentTriageDto?>;
