using MediatR;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Commands.PlanRelease;

public sealed record PlanReleaseCommand(Guid ProductId, Guid Id) : IRequest<ReleaseDto>;
