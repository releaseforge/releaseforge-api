using MediatR;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Queries.GetDeploymentTrackerEmailPreview;

internal sealed class GetDeploymentTrackerEmailPreviewQueryHandler(
    IDeploymentTrackerRepository trackerRepository,
    DeploymentEmailBuilder emailBuilder)
    : IRequestHandler<GetDeploymentTrackerEmailPreviewQuery, DeploymentEmailPreviewDto?>
{
    public async Task<DeploymentEmailPreviewDto?> Handle(
        GetDeploymentTrackerEmailPreviewQuery request,
        CancellationToken cancellationToken)
    {
        var tracker = await trackerRepository.GetDetailAsync(request.Id, cancellationToken);

        if (tracker is null)
            return null;

        var kind = request.Seq is not null
            ? EmailOutboxKind.Update
            : tracker.EndedAtUtc is not null
                ? EmailOutboxKind.Closed
                : EmailOutboxKind.Started;

        // The preview comes from the same builder the worker uses, so what is shown is what
        // is mailed.
        var content = emailBuilder.BuildThread(tracker, kind, request.Seq);

        return new DeploymentEmailPreviewDto(
            kind.ToString(),
            content.Subject,
            content.HtmlBody,
            content.InReplyTo,
            content.References);
    }
}
