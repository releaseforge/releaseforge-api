using MediatR;

namespace ReleaseForge.Application.DeploymentTrackers.Queries.GetDeploymentTrackerEmailPreview;

/// <summary>
/// <paramref name="Seq"/> selects the update whose mail is previewed. Without it the preview
/// shows the mail that would be sent next: the closing mail for a finished deployment, the
/// opening mail otherwise.
/// </summary>
public sealed record GetDeploymentTrackerEmailPreviewQuery(Guid Id, int? Seq)
    : IRequest<DeploymentEmailPreviewDto?>;

public sealed record DeploymentEmailPreviewDto(
    string Kind,
    string Subject,
    string HtmlBody,
    string? InReplyTo,
    string? References);
