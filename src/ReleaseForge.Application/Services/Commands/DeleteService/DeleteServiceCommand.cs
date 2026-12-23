using MediatR;

namespace ReleaseForge.Application.Services.Commands.DeleteService;

public sealed record DeleteServiceCommand(Guid ProductId, Guid Id) : IRequest;
