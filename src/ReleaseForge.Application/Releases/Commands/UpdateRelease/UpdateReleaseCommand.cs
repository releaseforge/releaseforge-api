using MediatR;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Commands.UpdateRelease;

public sealed record UpdateReleaseCommand(
    Guid ProductId,
    Guid Id,
    string Version,
    string Title,
    string? Description,
    IReadOnlyList<ReleaseItemInput>? Items) : IRequest<ReleaseDto>;
