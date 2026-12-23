using MediatR;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Commands.CreateRelease;

public sealed record CreateReleaseCommand(
    Guid ProductId,
    string Version,
    string Title,
    string? Description,
    IReadOnlyList<ReleaseItemInput> Items) : IRequest<ReleaseDto>;
