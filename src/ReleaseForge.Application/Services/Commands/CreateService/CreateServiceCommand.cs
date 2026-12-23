using MediatR;
using ReleaseForge.Application.Common.Dto;
using ReleaseForge.Application.Services.Dto;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Services.Commands.CreateService;

public sealed record CreateServiceCommand(
    Guid ProductId,
    string Name,
    ServiceKind Kind,
    string? Description,
    string? RepositoryUrl,
    string? DefaultBranch,
    string? Path,
    Guid? DevOpsOwnerId,
    List<TeamMemberInput>? Members = null,
    bool SetupDefaults = true) : IRequest<ServiceDto>;
