using MediatR;
using ReleaseForge.Application.Common.Dto;
using ReleaseForge.Application.Services.Dto;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Services.Commands.UpdateService;

public sealed record UpdateServiceCommand(
    Guid ProductId,
    Guid Id,
    string Name,
    ServiceKind Kind,
    string? Description,
    string? RepositoryUrl,
    string? DefaultBranch,
    string? Path,
    Guid? DevOpsOwnerId,
    List<TeamMemberInput>? Members = null) : IRequest<ServiceDto>;
