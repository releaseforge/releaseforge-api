using MediatR;
using ReleaseForge.Application.Services.Dto;

namespace ReleaseForge.Application.Services.Queries.GetProductServices;

public sealed record GetProductServicesQuery(Guid ProductId) : IRequest<List<ServiceDto>>;
