using MediatR;
using ReleaseForge.Application.DeploymentRequests.Dto;

namespace ReleaseForge.Application.DeploymentRequests.Commands.CreateDeploymentRequest;

public sealed record DeploymentContributorInput(Guid UserId, string Role);

public sealed record CreateDeploymentRequestCommand(
    Guid ProductId,
    Guid ReleaseId,
    Guid EnvironmentId,
    List<Guid> ServiceIds,
    string DeploymentType,
    List<string> Technologies,
    List<DeploymentContributorInput> Contributors,
    List<string> PreflightChecks,
    string NotesHtml,
    Guid? DevOpsOwnerId,
    List<Guid> ApproverIds,
    List<Guid> NotifyUserIds,
    Guid RequestedById,
    DateTime? ScheduledAt) : IRequest<DeploymentRequestDto>;
