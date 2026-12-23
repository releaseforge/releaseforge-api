using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Infrastructure.Email;

/// <summary>
/// MailKit transport. Sending happens only here, from the outbox worker; request handlers
/// never wait for SMTP.
/// </summary>
internal sealed class SmtpEmailSender(
    SmtpSettings settings,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken = default)
    {
        if (!settings.Enabled)
        {
            logger.LogInformation(
                "Smtp is disabled. Would send '{Subject}' to {To} (cc {Cc}).",
                email.Subject,
                string.Join(", ", email.To),
                string.Join(", ", email.Cc));

            return;
        }

        var message = Compose(email);

        using var client = new SmtpClient { Timeout = settings.TimeoutSeconds * 1000 };

        var secure = settings.UseStartTls
            ? SecureSocketOptions.StartTls
            : settings.Port == 465
                ? SecureSocketOptions.SslOnConnect
                : SecureSocketOptions.None;

        await client.ConnectAsync(settings.Host, settings.Port, secure, cancellationToken);

        if (!string.IsNullOrWhiteSpace(settings.User))
            await client.AuthenticateAsync(settings.User, settings.Password, cancellationToken);

        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    /// <summary>Builds the MIME message, including CID linked resources for inline images.</summary>
    internal static MimeMessage Compose(OutgoingEmail email)
    {
        var message = new MimeMessage();

        // Defense in depth: header values must never contain CR/LF even if a builder missed one.
        message.From.Add(new MailboxAddress(
            StripLineBreaks(email.FromName),
            StripLineBreaks(email.FromAddress)));

        foreach (var address in email.To)
            message.To.Add(MailboxAddress.Parse(StripLineBreaks(address)));

        foreach (var address in email.Cc)
            message.Cc.Add(MailboxAddress.Parse(StripLineBreaks(address)));

        message.Subject = StripLineBreaks(email.Subject);
        message.Date = DateTimeOffset.UtcNow;

        // MailKit stores ids without angle brackets and adds them when writing the headers.
        message.MessageId = WithoutBrackets(StripLineBreaks(email.MessageId));

        if (!string.IsNullOrWhiteSpace(email.InReplyTo))
            message.InReplyTo = WithoutBrackets(StripLineBreaks(email.InReplyTo));

        foreach (var reference in EmailAddressList.Split(email.References))
            message.References.Add(WithoutBrackets(StripLineBreaks(reference)));

        var bodyBuilder = new BodyBuilder { HtmlBody = email.HtmlBody };

        foreach (var image in email.InlineImages ?? [])
        {
            var resource = bodyBuilder.LinkedResources.Add(
                image.FileName,
                image.Content,
                ContentType.Parse(image.ContentType));

            resource.ContentId = image.ContentId;
            resource.ContentDisposition = new ContentDisposition(ContentDisposition.Inline);
        }

        message.Body = bodyBuilder.ToMessageBody();
        return message;
    }

    private static string WithoutBrackets(string value) => value.Trim().Trim('<', '>');

    private static string StripLineBreaks(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)).Trim();
}
