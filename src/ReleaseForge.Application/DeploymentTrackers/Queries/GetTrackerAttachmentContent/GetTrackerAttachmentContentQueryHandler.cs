using MediatR;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Queries.GetTrackerAttachmentContent;

internal sealed class GetTrackerAttachmentContentQueryHandler(
    IAttachmentStorage attachmentStorage)
    : IRequestHandler<GetTrackerAttachmentContentQuery, AttachmentContent?>
{
    public Task<AttachmentContent?> Handle(
        GetTrackerAttachmentContentQuery request,
        CancellationToken cancellationToken)
    {
        return attachmentStorage.OpenReadAsync(request.AttachmentId, cancellationToken);
    }
}
