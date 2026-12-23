using MediatR;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Queries.GetTrackerAttachmentContent;

/// <summary>Bytes for the streaming download endpoint. Read without tracking, one id only.</summary>
public sealed record GetTrackerAttachmentContentQuery(Guid AttachmentId) : IRequest<AttachmentContent?>;
