using MediatR;
using ReleaseForge.Application.Pipelines.Dto;

namespace ReleaseForge.Application.Pipelines.Queries.GetServicePipelines;

public sealed record GetServicePipelinesQuery(Guid ServiceId) : IRequest<List<PipelineDto>>;
