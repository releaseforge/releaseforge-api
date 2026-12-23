using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentTrackers.Emails;

/// <summary>A composed mail, ready to be queued in the outbox.</summary>
public sealed record DeploymentEmailContent(
    string Subject,
    string HtmlBody,
    string MessageId,
    string? InReplyTo,
    string? References,
    IReadOnlyList<EmailOutboxInlineImage>? InlineImages = null);
