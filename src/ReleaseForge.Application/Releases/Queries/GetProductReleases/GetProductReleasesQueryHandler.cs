using MediatR;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Queries.GetProductReleases;

internal sealed class GetProductReleasesQueryHandler(
    IReleaseRepository releaseRepository) : IRequestHandler<GetProductReleasesQuery, List<ReleaseDto>>
{
    public async Task<List<ReleaseDto>> Handle(GetProductReleasesQuery request, CancellationToken cancellationToken)
    {
        var releases = await releaseRepository.GetByProductIdAsync(request.ProductId, cancellationToken);

        return releases.Select(ReleaseDtoFactory.From).ToList();
    }
}
