using MediatR;
using ReleaseForge.Application.Environments.Dto;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Environments.Queries.GetProductEnvironments;

internal sealed class GetProductEnvironmentsQueryHandler(
    IEnvironmentRepository environmentRepository) : IRequestHandler<GetProductEnvironmentsQuery, List<EnvironmentDto>>
{
    public async Task<List<EnvironmentDto>> Handle(GetProductEnvironmentsQuery request, CancellationToken cancellationToken)
    {
        var environments = await environmentRepository.GetByProductIdAsync(request.ProductId, cancellationToken);

        return environments
            .Select(e => new EnvironmentDto(e.Id, e.ProductId, e.Name, e.Slug, e.SortOrder))
            .ToList();
    }
}
