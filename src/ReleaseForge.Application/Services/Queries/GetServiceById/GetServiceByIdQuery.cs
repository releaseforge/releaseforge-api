using MediatR;
using ReleaseForge.Application.Services.Dto;

namespace ReleaseForge.Application.Services.Queries.GetServiceById;

public sealed record GetServiceByIdQuery(Guid ProductId, Guid Id) : IRequest<ServiceDto?>;
