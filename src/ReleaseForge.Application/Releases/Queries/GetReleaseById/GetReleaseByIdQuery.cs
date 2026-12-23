using MediatR;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Queries.GetReleaseById;

public sealed record GetReleaseByIdQuery(Guid ProductId, Guid Id) : IRequest<ReleaseDto?>;
