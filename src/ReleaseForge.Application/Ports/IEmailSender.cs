namespace ReleaseForge.Application.Ports;

/// <summary>One CID image that travels inside the mail body.</summary>
public sealed record OutgoingEmailInlineImage(
    string ContentId,
    string ContentType,
    string FileName,
    byte[] Content);

/// <summary>A mail handed to the transport. Threading ids keep angle brackets, as stored.</summary>
public sealed record OutgoingEmail(
    string FromAddress,
    string FromName,
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc,
    string Subject,
    string HtmlBody,
    string MessageId,
    string? InReplyTo,
    string? References,
    IReadOnlyList<OutgoingEmailInlineImage>? InlineImages = null);

public interface IEmailSender
{
    Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken = default);
}
