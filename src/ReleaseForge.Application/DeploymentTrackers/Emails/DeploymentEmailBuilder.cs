using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.DeploymentTrackers.Emails;

/// <summary>
/// The one template used for every tracker mail, and by the preview endpoint. It is a pure
/// composer: it never talks to SMTP and never touches the database.
/// </summary>
public sealed class DeploymentEmailBuilder(DeploymentEmailSettings settings, IHtmlSanitizer sanitizer)
{
    public const string ReminderSubject = "Upcoming Deployment Notification";
    public const int ReminderLeadMinutes = 10;

    /// <summary>Upper bound on CID images embedded in one mail.</summary>
    public const int MaxInlineImagesPerMail = 10;

    /// <summary>Upper bound on the combined decoded size of CID images in one mail.</summary>
    public const int MaxInlineImageTotalBytesPerMail = 128 * 1024;

    private static readonly Regex LineBreaks = new(@"[\r\n\t]+", RegexOptions.Compiled);

    /// <summary>Reminder rows sit before the first thread mail but are not part of the thread.</summary>
    private const int ReminderOrderKey = -1;

    private const string FontFamily =
        "-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";

    private const string Muted = "#6b7280";
    private const string Border = "#e2e5ea";

    private static readonly Regex ImageTag = new(
        @"<img\b[^>]*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex SourceAttribute = new(
        @"src\s*=\s*[""'](?<url>[^""']+)[""']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex InlineDataImage = new(
        @"\Adata:image/(?<type>png|jpe?g|gif|webp);base64,(?<data>[A-Za-z0-9+/=\s]+)\z",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public DeploymentEmailSettings Settings => settings;

    public static string ThreadSubject(string name) => $"Deployment: {SingleLine(name)}";

    /// <summary>
    /// Builds the Started, Update or Closed mail. The table always carries every update up
    /// to <paramref name="upToSeq"/>, which is how one thread accumulates the full picture.
    /// </summary>
    public DeploymentEmailContent BuildThread(
        DeploymentTracker tracker,
        EmailOutboxKind kind,
        int? upToSeq = null)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        var updates = tracker.Updates
            .Where(update => upToSeq is null || update.Seq <= upToSeq)
            .OrderBy(update => update.Seq)
            .ToList();

        var isRoot = kind == EmailOutboxKind.Started;
        var messageId = NewMessageId();

        // The first mail roots the thread; everything else replies to it. A reminder is
        // built separately and never carries these headers.
        var root = isRoot ? null : tracker.ThreadRootMessageId;
        var inlineImages = new List<EmailOutboxInlineImage>();

        return new DeploymentEmailContent(
            ThreadSubject(tracker.Name),
            ComposeThread(tracker, updates, inlineImages),
            messageId,
            root,
            root,
            inlineImages);
    }

    public DeploymentEmailContent BuildReminder(DeploymentTracker tracker)
    {
        ArgumentNullException.ThrowIfNull(tracker);

        return new DeploymentEmailContent(
            ReminderSubject,
            ComposeReminder(tracker),
            NewMessageId(),
            InReplyTo: null,
            References: null);
    }

    /// <summary>
    /// Creates the outbox row for a thread mail. For the first mail this also stamps the
    /// tracker's thread root, so later mails reply to the same Message-ID.
    /// </summary>
    public EmailOutboxMessage QueueThreadMail(
        DeploymentTracker tracker,
        EmailOutboxKind kind,
        int? updateSeq = null)
    {
        if (kind is not (EmailOutboxKind.Started or EmailOutboxKind.Update or EmailOutboxKind.Closed))
            throw new ArgumentException("Only Started, Update and Closed mails belong to the thread.", nameof(kind));

        if (kind == EmailOutboxKind.Update && updateSeq is null)
            throw new ArgumentException("An update mail needs the update sequence.", nameof(updateSeq));

        var content = BuildThread(tracker, kind);

        if (kind == EmailOutboxKind.Started)
            tracker.SetThreadRootMessageId(content.MessageId);

        var orderKey = kind switch
        {
            EmailOutboxKind.Started => 0,
            EmailOutboxKind.Update => updateSeq!.Value,
            _ => int.MaxValue
        };

        var now = DateTime.UtcNow;

        return new EmailOutboxMessage(
            tracker.Id,
            kind,
            updateSeq,
            orderKey,
            ToEmails(tracker),
            CcEmails(tracker),
            content.Subject,
            content.HtmlBody,
            content.MessageId,
            content.InReplyTo,
            content.References,
            now,
            inlineImages: content.InlineImages);
    }

    /// <summary>The reminder row, due ten minutes before the scheduled start.</summary>
    public EmailOutboxMessage QueueReminder(DeploymentTracker tracker)
    {
        var content = BuildReminder(tracker);
        var now = DateTime.UtcNow;

        return new EmailOutboxMessage(
            tracker.Id,
            EmailOutboxKind.Reminder,
            updateSeq: null,
            ReminderOrderKey,
            ToEmails(tracker),
            CcEmails(tracker),
            content.Subject,
            content.HtmlBody,
            content.MessageId,
            content.InReplyTo,
            content.References,
            now,
            tracker.ScheduledAtUtc.AddMinutes(-ReminderLeadMinutes));
    }

    /// <summary>
    /// Recomputes a pending reminder after the schedule or recipients changed. The due
    /// time stays ten minutes before the new start.
    /// </summary>
    public void RefreshReminder(EmailOutboxMessage reminder, DeploymentTracker tracker)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        ArgumentNullException.ThrowIfNull(tracker);

        var content = BuildReminder(tracker);

        reminder.RescheduleReminder(
            tracker.ScheduledAtUtc.AddMinutes(-ReminderLeadMinutes),
            content.MessageId,
            ToEmails(tracker),
            CcEmails(tracker),
            content.Subject,
            content.HtmlBody);
    }

    /// <summary>Addresses of every To recipient, comma separated for the outbox column.</summary>
    public static string ToEmails(DeploymentTracker tracker) =>
        EmailAddressList.Join(tracker.Recipients
            .Where(recipient => recipient.Type == DeploymentRecipientType.To)
            .Select(recipient => recipient.Email));

    public static string CcEmails(DeploymentTracker tracker) =>
        EmailAddressList.Join(tracker.Recipients
            .Where(recipient => recipient.Type == DeploymentRecipientType.Cc)
            .Select(recipient => recipient.Email));

    private string NewMessageId()
    {
        var domain = string.IsNullOrWhiteSpace(settings.MessageIdDomain)
            ? DeploymentEmailSettings.DefaultMessageIdDomain
            : settings.MessageIdDomain.Trim();

        return $"<{Guid.NewGuid():N}@{domain}>";
    }

    private string ComposeThread(
        DeploymentTracker tracker,
        IReadOnlyList<DeploymentTrackerUpdate> updates,
        List<EmailOutboxInlineImage> inlineImages)
    {
        var body = new StringBuilder();

        if (tracker.EndedAtUtc is not null)
            body.Append(ComposeBanner(tracker));

        body.Append(ComposeHeader(tracker));
        body.Append(ComposeLink(tracker));
        body.Append(ComposeTable(updates));

        if (updates.Count > 0)
            body.Append(ComposeDetails(tracker, updates, inlineImages));

        body.Append(ComposeFooter());

        return Wrap(ThreadSubject(tracker.Name), body.ToString());
    }

    private static string ComposeBanner(DeploymentTracker tracker)
    {
        var color = tracker.Status switch
        {
            DeploymentTrackerStatus.Success => "#15803d",
            DeploymentTrackerStatus.Failed => "#b91c1c",
            DeploymentTrackerStatus.RolledBack => "#b45309",
            _ => "#1d4ed8"
        };

        var duration = tracker.StartedAtUtc is { } started && tracker.EndedAtUtc is { } ended
            ? $"Total duration: {FormatDuration(ended - started)} · Ended {FormatTime(ended)} UTC"
            : $"Ended {FormatTime(tracker.EndedAtUtc!.Value)} UTC";

        return $"""
            <tr><td style="padding:18px 24px;background-color:{color};color:#ffffff;">
              <div style="font-size:11px;letter-spacing:1.2px;text-transform:uppercase;opacity:.85;">Final status</div>
              <div style="font-size:20px;font-weight:700;margin-top:2px;">{TrackerStatusLabel(tracker.Status)}</div>
              <div style="font-size:13px;margin-top:2px;">{Escape(duration)}</div>
            </td></tr>
            """;
    }

    private static string ComposeHeader(DeploymentTracker tracker)
    {
        var body = new StringBuilder();

        body.Append("<tr><td style=\"padding:22px 24px 6px 24px;\">");
        body.Append($"<div style=\"font-size:11px;letter-spacing:1.2px;text-transform:uppercase;color:{Muted};\">Deployment tracker</div>");
        body.Append($"<h1 style=\"margin:6px 0 10px 0;font-size:21px;line-height:1.3;color:#111827;\">{Escape(tracker.Name)}</h1>");
        body.Append(
            $"<div style=\"font-size:13px;color:{Muted};\">{Escape(tracker.Environment)} · {StatusPill(tracker.Status)} · Scheduled {FormatTime(tracker.ScheduledAtUtc)} UTC</div>");

        if (!string.IsNullOrWhiteSpace(tracker.Description))
            body.Append($"<div style=\"margin-top:10px;font-size:13px;color:#4b5563;\">{Escape(tracker.Description)}</div>");

        body.Append("</td></tr>");
        return body.ToString();
    }

    private string ComposeLink(DeploymentTracker tracker) =>
        $"""
        <tr><td style="padding:14px 24px 0 24px;">
          <a href="{Escape(settings.TrackerUrl(tracker.Id))}" style="display:inline-block;background-color:#1d4ed8;color:#ffffff;padding:9px 15px;border-radius:6px;text-decoration:none;font-size:13px;font-weight:600;">Open in ReleaseForge</a>
        </td></tr>
        """;

    private static string ComposeTable(IReadOnlyList<DeploymentTrackerUpdate> updates)
    {
        var body = new StringBuilder();

        body.Append("<tr><td style=\"padding:20px 24px 0 24px;\">");
        body.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"border-collapse:collapse;font-size:13px;\">");
        body.Append("<thead><tr>");
        body.Append(TableHeader("Time (UTC)", "118"));
        body.Append(TableHeader("Updated By", "110"));
        body.Append(TableHeader("Component", "96"));
        body.Append(TableHeader("Status", "86"));
        body.Append(TableHeader("Summary", null));
        body.Append($"<th align=\"right\" style=\"padding:8px 6px;border-bottom:2px solid {Border};font-size:11px;text-transform:uppercase;letter-spacing:.6px;color:{Muted};\">Ref</th>");
        body.Append("</tr></thead><tbody>");

        foreach (var update in updates)
        {
            body.Append("<tr>");
            body.Append(TableCell(FormatTime(update.TimeUtc), "color:#374151;white-space:nowrap;"));
            body.Append(TableCell(Escape(update.UpdatedBy), "color:#374151;"));
            body.Append(TableCell(
                string.IsNullOrWhiteSpace(update.Component) ? "—" : Escape(update.Component),
                "color:#374151;"));
            body.Append(TableCell(UpdateStatusPill(update.Status), null));
            body.Append(TableCell(Escape(update.Summary), "color:#111827;"));
            body.Append(TableCell(
                update.Version > 1 ? $"#{update.Seq} <span style=\"color:{Muted};font-weight:400;\">(edited v{update.Version})</span>" : $"#{update.Seq}",
                "color:#111827;font-weight:600;white-space:nowrap;",
                align: "right"));
            body.Append("</tr>");
        }

        body.Append("</tbody></table>");
        body.Append("</td></tr>");

        return body.ToString();
    }

    private static string TableHeader(string label, string? width) =>
        width is null
            ? $"<th align=\"left\" style=\"padding:8px 6px;border-bottom:2px solid {Border};font-size:11px;text-transform:uppercase;letter-spacing:.6px;color:{Muted};\">{label}</th>"
            : $"<th align=\"left\" width=\"{width}\" style=\"padding:8px 6px;border-bottom:2px solid {Border};font-size:11px;text-transform:uppercase;letter-spacing:.6px;color:{Muted};\">{label}</th>";

    private static string TableCell(string html, string? extraStyle, string align = "left") =>
        $"<td align=\"{align}\" style=\"padding:10px 6px;border-bottom:1px solid #eef0f3;vertical-align:top;{extraStyle}\">{html}</td>";

    private string ComposeDetails(
        DeploymentTracker tracker,
        IReadOnlyList<DeploymentTrackerUpdate> updates,
        List<EmailOutboxInlineImage> inlineImages)
    {
        var body = new StringBuilder();

        body.Append("<tr><td style=\"padding:22px 24px 0 24px;\">");
        body.Append($"<div style=\"font-size:11px;letter-spacing:1.2px;text-transform:uppercase;color:{Muted};\">Update details</div>");
        body.Append("</td></tr>");

        foreach (var update in updates)
            body.Append(ComposeDetailBlock(tracker, update, inlineImages));

        return body.ToString();
    }

    private string ComposeDetailBlock(
        DeploymentTracker tracker,
        DeploymentTrackerUpdate update,
        List<EmailOutboxInlineImage> inlineImages)
    {
        var body = new StringBuilder();

        body.Append("<tr><td style=\"padding:12px 24px 0 24px;\">");
        body.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" style=\"border:1px solid #e8eaee;border-radius:8px;\">");

        // Heading: the number matches the Ref column of the table above.
        body.Append("<tr><td style=\"padding:12px 14px;background-color:#fafbfc;border-bottom:1px solid #eef0f3;\">");
        body.Append($"<span style=\"font-weight:600;color:#111827;\">Update #{update.Seq}</span>");
        body.Append($"<span style=\"color:{Muted};\"> · {FormatTime(update.TimeUtc)} UTC · {Escape(update.UpdatedBy)}</span>");
        if (update.Version > 1)
            body.Append($"<span style=\"color:{Muted};\"> · edited, version {update.Version}</span>");
        body.Append("</td></tr>");

        var details = ComposeDetailsHtml(tracker, update, inlineImages);
        var notes = string.IsNullOrWhiteSpace(update.Notes) ? null : update.Notes.Trim();

        body.Append("<tr><td style=\"padding:14px;\">");

        if (details is not null)
            body.Append(details);
        else if (notes is null && !HasAttachments(update))
            body.Append($"<div style=\"color:{Muted};\">No further details were recorded.</div>");

        if (notes is not null)
        {
            body.Append(
                $"<div style=\"margin-top:10px;padding:10px 12px;background-color:#f8f9fb;border-left:3px solid #d8dce3;color:#374151;white-space:pre-wrap;\">{Escape(notes)}</div>");
        }

        body.Append(ComposeAttachments(update));
        body.Append("</td></tr>");
        body.Append("</table>");
        body.Append("</td></tr>");

        return body.ToString();
    }

    /// <summary>
    /// Rich text is sanitized again here, cropped if huge, and stripped of its images: a mail
    /// cannot show a login-protected attachment, so each image becomes a link.
    /// </summary>
    private string? ComposeDetailsHtml(
        DeploymentTracker tracker,
        DeploymentTrackerUpdate update,
        List<EmailOutboxInlineImage> inlineImages)
    {
        if (string.IsNullOrWhiteSpace(update.DetailsHtml))
            return null;

        var cleaned = sanitizer.Sanitize(update.DetailsHtml);
        if (string.IsNullOrWhiteSpace(cleaned))
            return null;

        var (cropped, truncated) = HtmlTruncator.Truncate(cleaned, DeploymentEmailSettings.DetailsTruncateAt);

        var body = new StringBuilder();
        body.Append($"<div style=\"color:#1f2937;\">{ReplaceImages(cropped, inlineImages)}</div>");

        if (truncated)
        {
            var url = $"{settings.TrackerUrl(tracker.Id)}#update-{update.Seq}";
            body.Append(
                $"<p style=\"margin:10px 0 0 0;\"><a href=\"{Escape(url)}\" style=\"color:#1d4ed8;\">View full update</a></p>");
        }

        return body.ToString();
    }

    private string ReplaceImages(string html, List<EmailOutboxInlineImage> inlineImages) =>
        ImageTag.Replace(html, match =>
        {
            var sourceMatch = SourceAttribute.Match(match.Value);
            if (!sourceMatch.Success)
                return $"<span style=\"color:{Muted};\">[image]</span>";

            var source = sourceMatch.Groups["url"].Value;

            if (TryAddInlineImage(match.Value, source, sourceMatch, inlineImages, out var withCid))
                return withCid;

            if (string.IsNullOrWhiteSpace(source))
                return $"<span style=\"color:{Muted};\">[image]</span>";

            var isAbsolute = source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                             source.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            var isRelative = source.StartsWith('/');

            if (!isAbsolute && !isRelative)
                return $"<span style=\"color:{Muted};\">[image]</span>";

            var url = isAbsolute ? source : settings.AbsoluteUrl(source);

            return $"<a href=\"{url}\" style=\"color:#1d4ed8;\">View image</a>";
        });

    /// <summary>
    /// Turns an allowed base64 data: image into a CID reference and records the bytes as a
    /// linked resource. Other images keep the existing link behaviour because a mail client
    /// cannot load a login-protected attachment URL directly.
    /// </summary>
    private bool TryAddInlineImage(
        string tag,
        string source,
        Match sourceMatch,
        List<EmailOutboxInlineImage> inlineImages,
        out string rewrittenTag)
    {
        rewrittenTag = string.Empty;

        var dataMatch = InlineDataImage.Match(source.Trim());
        if (!dataMatch.Success)
            return false;

        byte[] content;
        try
        {
            var payload = Regex.Replace(dataMatch.Groups["data"].Value, @"\s+", string.Empty);
            content = Convert.FromBase64String(payload);
        }
        catch (FormatException)
        {
            return false;
        }

        if (content.Length == 0)
            return false;

        // Legacy rows may predate ingestion limits, and one thread mail can contain images
        // from many updates. Cap both the count and the combined decoded bytes; over-limit
        // images fall back to a plain placeholder instead of bloating the message.
        if (content.Length > TrackerContentLimits.MaxInlineImageBytes ||
            inlineImages.Count >= MaxInlineImagesPerMail ||
            inlineImages.Sum(image => (long)image.Content.Length) + content.Length > MaxInlineImageTotalBytesPerMail)
        {
            return false;
        }

        var type = dataMatch.Groups["type"].Value.ToLowerInvariant();
        var (contentType, extension) = type switch
        {
            "png" => ("image/png", "png"),
            "jpg" or "jpeg" => ("image/jpeg", "jpg"),
            "gif" => ("image/gif", "gif"),
            _ => ("image/webp", "webp")
        };

        var contentId = $"{Guid.NewGuid():N}@{Domain()}";
        inlineImages.Add(new EmailOutboxInlineImage(
            contentId,
            contentType,
            $"inline-{inlineImages.Count + 1}.{extension}",
            content));

        var urlIndex = sourceMatch.Groups["url"].Index;
        rewrittenTag = tag[..urlIndex] + "cid:" + contentId + tag[(urlIndex + source.Length)..];

        return true;
    }

    private string Domain()
    {
        var domain = string.IsNullOrWhiteSpace(settings.MessageIdDomain)
            ? DeploymentEmailSettings.DefaultMessageIdDomain
            : settings.MessageIdDomain.Trim();

        return domain;
    }

    private string ComposeAttachments(DeploymentTrackerUpdate update)
    {
        var attachments = update.Attachments
            .Where(attachment => !attachment.IsDeleted)
            .OrderBy(attachment => attachment.UploadedAt)
            .ToList();

        if (attachments.Count == 0)
            return string.Empty;

        var body = new StringBuilder();
        body.Append("<div style=\"margin-top:14px;\">");
        body.Append($"<div style=\"font-size:11px;text-transform:uppercase;letter-spacing:.6px;color:{Muted};margin-bottom:6px;\">Attachments</div>");

        foreach (var attachment in attachments)
        {
            var url = settings.AbsoluteUrl(DeploymentTrackerPaths.AttachmentContentUrl(attachment.Id));
            var description = string.IsNullOrWhiteSpace(attachment.Description)
                ? string.Empty
                : $"<br><span style=\"font-size:12px;color:{Muted};\">{Escape(attachment.Description)}</span>";

            body.Append(
                $"<a href=\"{Escape(url)}\" style=\"display:inline-block;margin:0 8px 8px 0;padding:8px 10px;border:1px solid #d8dce3;border-radius:6px;color:#111827;text-decoration:none;font-size:13px;\"><span style=\"font-weight:600;\">{Escape(attachment.FileName)}</span> <span style=\"color:{Muted};\">({FormatSize(attachment.SizeBytes)})</span>{description}</a>");
        }

        body.Append($"<div style=\"font-size:11px;color:#9ca3af;\">Files open in ReleaseForge and require sign-in.</div>");
        body.Append("</div>");

        return body.ToString();
    }

    private static bool HasAttachments(DeploymentTrackerUpdate update) =>
        update.Attachments.Any(attachment => !attachment.IsDeleted);

    private string ComposeReminder(DeploymentTracker tracker)
    {
        var body = new StringBuilder();

        body.Append("<tr><td style=\"padding:24px 24px 4px 24px;\">");
        body.Append($"<div style=\"font-size:11px;letter-spacing:1.2px;text-transform:uppercase;color:{Muted};\">Upcoming deployment</div>");
        body.Append($"<h1 style=\"margin:6px 0 10px 0;font-size:21px;line-height:1.3;color:#111827;\">{Escape(tracker.Name)}</h1>");
        body.Append(
            $"<div style=\"font-size:14px;color:#374151;\">Starts {FormatTime(tracker.ScheduledAtUtc)} UTC · {Escape(tracker.Environment)}</div>");

        if (!string.IsNullOrWhiteSpace(tracker.Description))
            body.Append($"<div style=\"margin-top:12px;font-size:13px;color:#4b5563;\">{Escape(tracker.Description)}</div>");

        body.Append("</td></tr>");
        body.Append(ComposeLink(tracker));
        body.Append(
            "<tr><td style=\"padding:16px 24px 0 24px;font-size:13px;color:#6b7280;\">This is a reminder sent 10 minutes before the scheduled start.</td></tr>");
        body.Append(ComposeFooter());

        return Wrap(ReminderSubject, body.ToString());
    }

    private static string ComposeFooter() =>
        $"""
        <tr><td style="padding:20px 24px 22px 24px;">
          <div style="border-top:1px solid #eef0f3;padding-top:14px;font-size:12px;color:{Muted};">
            Generated on: {FormatTime(DateTime.UtcNow)} UTC<br>
            {DeploymentEmailSettings.AutomationFooter}
          </div>
        </td></tr>
        """;

    private static string Wrap(string title, string body) =>
        $"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>{Escape(title)}</title>
        </head>
        <body style="margin:0;padding:0;background-color:#f4f5f7;">
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#f4f5f7;padding:24px 12px;">
        <tr><td align="center">
        <table role="presentation" width="700" cellpadding="0" cellspacing="0" border="0" style="width:700px;max-width:700px;background-color:#ffffff;border:1px solid {Border};border-radius:10px;font-family:{FontFamily};font-size:14px;line-height:1.5;color:#1f2937;">
        {body}
        </table>
        </td></tr>
        </table>
        </body>
        </html>
        """;

    private static string StatusPill(DeploymentTrackerStatus status) => Pill(
        TrackerStatusLabel(status),
        status switch
        {
            DeploymentTrackerStatus.Success => ("#dcfce7", "#166534"),
            DeploymentTrackerStatus.Failed => ("#fee2e2", "#b91c1c"),
            DeploymentTrackerStatus.RolledBack => ("#fef3c7", "#92400e"),
            DeploymentTrackerStatus.InProgress => ("#dbeafe", "#1d4ed8"),
            _ => ("#e5e7eb", "#4b5563")
        });

    private static string UpdateStatusPill(DeploymentUpdateStatus status) => Pill(
        UpdateStatusLabel(status),
        status switch
        {
            DeploymentUpdateStatus.Done => ("#dcfce7", "#166534"),
            DeploymentUpdateStatus.Verified => ("#ccfbf1", "#0f766e"),
            DeploymentUpdateStatus.Issue => ("#fef3c7", "#92400e"),
            DeploymentUpdateStatus.Blocked => ("#fee2e2", "#b91c1c"),
            _ => ("#dbeafe", "#1d4ed8")
        });

    private static string Pill(string label, (string Background, string Foreground) colors) =>
        $"<span style=\"display:inline-block;padding:2px 8px;border-radius:999px;background-color:{colors.Background};color:{colors.Foreground};font-size:12px;font-weight:600;white-space:nowrap;\">{label}</span>";

    private static string TrackerStatusLabel(DeploymentTrackerStatus status) => status switch
    {
        DeploymentTrackerStatus.Success => "Success",
        DeploymentTrackerStatus.Failed => "Failed",
        DeploymentTrackerStatus.RolledBack => "Rolled back",
        DeploymentTrackerStatus.InProgress => "In progress",
        _ => "Scheduled"
    };

    private static string UpdateStatusLabel(DeploymentUpdateStatus status) => status switch
    {
        DeploymentUpdateStatus.Done => "Done",
        DeploymentUpdateStatus.Verified => "Verified",
        DeploymentUpdateStatus.Issue => "Issue",
        DeploymentUpdateStatus.Blocked => "Blocked",
        _ => "In progress"
    };

    private static string FormatTime(DateTime value) =>
        value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string FormatDuration(TimeSpan span)
    {
        var parts = new List<string>();

        if (span.Days > 0)
            parts.Add($"{span.Days} d");

        if (span.Hours > 0)
            parts.Add($"{span.Hours} h");

        if (span.Minutes > 0 || parts.Count == 0)
            parts.Add($"{span.Minutes} min");

        return string.Join(" ", parts);
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024d:0.#} KB",
        _ => $"{bytes / (1024d * 1024d):0.#} MB"
    };

    private static string Escape(string value) => WebUtility.HtmlEncode(value);

    private static string SingleLine(string value) => LineBreaks.Replace(value ?? string.Empty, " ").Trim();
}
