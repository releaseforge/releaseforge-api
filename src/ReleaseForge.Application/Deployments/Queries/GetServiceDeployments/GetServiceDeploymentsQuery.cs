using MediatR;
using ReleaseForge.Application.Deployments.Dto;

namespace ReleaseForge.Application.Deployments.Queries.GetServiceDeployments;

public sealed record GetServiceDeploymentsQuery(Guid ServiceId) : IRequest<List<DeploymentDto>>;
