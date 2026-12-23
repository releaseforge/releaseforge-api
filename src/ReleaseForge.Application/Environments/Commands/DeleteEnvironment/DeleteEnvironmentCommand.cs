using MediatR;

namespace ReleaseForge.Application.Environments.Commands.DeleteEnvironment;

public sealed record DeleteEnvironmentCommand(Guid ProductId, Guid Id) : IRequest;
