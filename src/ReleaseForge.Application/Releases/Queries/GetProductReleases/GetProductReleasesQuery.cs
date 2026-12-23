using MediatR;
using ReleaseForge.Application.Releases.Dto;

namespace ReleaseForge.Application.Releases.Queries.GetProductReleases;

public sealed record GetProductReleasesQuery(Guid ProductId) : IRequest<List<ReleaseDto>>;
