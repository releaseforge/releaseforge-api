using MediatR;
using ReleaseForge.Application.Services.Dto;

namespace ReleaseForge.Application.Services.Queries.GetService;

public sealed record GetServiceQuery(Guid Id) : IRequest<ServiceDto?>;
