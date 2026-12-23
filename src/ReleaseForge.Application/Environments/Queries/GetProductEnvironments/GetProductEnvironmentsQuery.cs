using MediatR;
using ReleaseForge.Application.Environments.Dto;

namespace ReleaseForge.Application.Environments.Queries.GetProductEnvironments;

public sealed record GetProductEnvironmentsQuery(Guid ProductId) : IRequest<List<EnvironmentDto>>;
