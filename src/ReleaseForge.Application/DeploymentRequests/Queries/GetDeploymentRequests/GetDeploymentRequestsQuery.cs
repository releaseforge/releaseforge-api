using MediatR;
using ReleaseForge.Application.DeploymentRequests.Dto;

namespace ReleaseForge.Application.DeploymentRequests.Queries.GetDeploymentRequests;

public sealed record GetDeploymentRequestsQuery(Guid ProductId, Guid? ReleaseId = null)
    : IRequest<List<DeploymentRequestDto>>;

public sealed record GetAllDeploymentRequestsQuery(Guid? ProductId = null)
    : IRequest<List<DeploymentRequestDto>>;
