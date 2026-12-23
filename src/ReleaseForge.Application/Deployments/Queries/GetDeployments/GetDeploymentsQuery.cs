using MediatR;
using ReleaseForge.Application.Deployments.Dto;

namespace ReleaseForge.Application.Deployments.Queries.GetDeployments;

public sealed record GetDeploymentsQuery(Guid? ProductId = null) : IRequest<List<DeploymentDto>>;
