using MediatR;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Queries.GetReleaseById;

internal sealed class GetReleaseByIdQueryHandler(
    IReleaseRepository releaseRepository) : IRequestHandler<GetReleaseByIdQuery, ReleaseDto?>
{
    public async Task<ReleaseDto?> Handle(GetReleaseByIdQuery request, CancellationToken cancellationToken)
    {
        var release = await releaseRepository.GetByIdAsync(request.ProductId, request.Id, cancellationToken);

        return release is null ? null : ReleaseDtoFactory.From(release);
    }
}
