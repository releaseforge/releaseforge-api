using MediatR;
using ReleaseForge.Application.Pipelines.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Pipelines.Queries.GetServicePipelines;

internal sealed class GetServicePipelinesQueryHandler(
    IPipelineRepository pipelineRepository) : IRequestHandler<GetServicePipelinesQuery, List<PipelineDto>>
{
    public async Task<List<PipelineDto>> Handle(GetServicePipelinesQuery request, CancellationToken cancellationToken)
    {
        var pipelines = await pipelineRepository.GetByServiceIdAsync(request.ServiceId, cancellationToken);

        return pipelines
            .Select(p => new PipelineDto(p.Id, p.ServiceId, p.Name, p.CreatedAt))
            .ToList();
    }
}
