using ReleaseForge.Application.Deployments.Triage;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Deployments.Dto;

public sealed record DeploymentTriageDto(
    Guid Id,
    string? ProbableCause,
    string? Category,
    string? Confidence,
    IReadOnlyList<string> Evidence,
    string? SuggestedAction,
    string Status,
    string Model,
    DateTime CreatedAt);

internal static class DeploymentTriageDtoFactory
{
    public static DeploymentTriageDto From(AiInsight insight)
    {
        var answer = insight.Status == AiInsightStatus.Ready
            ? TriageAnswer.FromJson(insight.PayloadJson)
            : null;

        return new DeploymentTriageDto(
            insight.Id,
            answer?.ProbableCause,
            answer?.Category,
            answer?.Confidence,
            answer?.Evidence ?? [],
            answer?.SuggestedAction,
            insight.Status.ToString(),
            insight.Model,
            insight.CreatedAt);
    }
}
