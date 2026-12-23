using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentRequests.Dto;

public sealed record DeploymentContributorDto(Guid UserId, string Role);

public sealed record DeploymentRequestDto(
    Guid Id,
    Guid ProductId,
    Guid ReleaseId,
    Guid EnvironmentId,
    IReadOnlyList<Guid> ServiceIds,
    string Status,
    string DeploymentType,
    IReadOnlyList<string> Technologies,
    IReadOnlyList<DeploymentContributorDto> Contributors,
    IReadOnlyList<string> PreflightChecks,
    string NotesHtml,
    Guid? DevOpsOwnerId,
    IReadOnlyList<Guid> ApproverIds,
    IReadOnlyList<Guid> NotifyUserIds,
    Guid RequestedById,
    DateTime? ScheduledAt,
    DateTime CreatedAt,
    DateTime? DecidedAt,
    Guid? DecidedById,
    string? DecisionNote);

internal static class DeploymentRequestDtoFactory
{
    public static DeploymentRequestDto From(DeploymentRequest request) => new(
        request.Id,
        request.ProductId,
        request.ReleaseId,
        request.EnvironmentId,
        request.ServiceIds,
        request.Status,
        request.DeploymentType,
        request.Technologies,
        request.Contributors
            .Select(contributor => new DeploymentContributorDto(contributor.UserId, contributor.Role))
            .ToList(),
        request.PreflightChecks,
        request.NotesHtml,
        request.DevOpsOwnerId,
        request.ApproverIds,
        request.NotifyUserIds,
        request.RequestedById,
        request.ScheduledAt,
        request.CreatedAt,
        request.DecidedAt,
        request.DecidedById,
        request.DecisionNote);
}
