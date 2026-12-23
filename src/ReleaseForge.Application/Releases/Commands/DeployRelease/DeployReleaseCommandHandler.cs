using MediatR;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.Ports;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Commands.DeployRelease;

internal sealed class DeployReleaseCommandHandler(
    IReleaseRepository releaseRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<DeployReleaseCommand, ReleaseDto>
{
    public async Task<ReleaseDto> Handle(DeployReleaseCommand request, CancellationToken cancellationToken)
    {
        var release = await releaseRepository.GetByIdAsync(request.ProductId, request.Id, cancellationToken)
            ?? throw new NotFoundException("Release", request.Id);

        release.Deploy();
        releaseRepository.Update(release);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ReleaseDtoFactory.From(release);
    }
}
