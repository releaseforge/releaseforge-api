using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.DeploymentRequests.Emails;

/// <summary>
/// Builds deployment request approval and decision notifications on the server. Every
/// client-influenced field is HTML-escaped and the rich-text notes are run through the
/// allowlist sanitizer here, so a client never supplies the final message body.
/// </summary>
public sealed class DeploymentRequestEmailBuilder(
    DeploymentEmailSettings settings,
    IHtmlSanitizer sanitizer)
{
    private const string FontFamily =
        "-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";
    private const string Muted = "#64748b";
    private const string Border = "#e2e8f0";

    private static readonly Regex HtmlTag = new(@"<[^>]+>", RegexOptions.Compiled);

    public EmailMessage? BuildApproval(
        DeploymentRequest request,
        Product product,
        Release release,
        DeploymentEnvironment environment,
        IReadOnlyCollection<Service> services,
        IReadOnlyList<DirectoryUser> users)
    {
        var requestedBy = Find(users, request.RequestedById);
        if (requestedBy is null)
            return null;

        var devOpsOwner = Find(users, request.DevOpsOwnerId);
        var approvers = Resolve(users, request.ApproverIds);
        var notifyUsers = Resolve(users, request.NotifyUserIds);
        var contributors = ResolveContributors(request, users);
        var team = DeploymentTeam(product, services, release, request.ServiceIds, users);
        var serviceEntries = ServiceEntries(release, services, request.ServiceIds);

        var to = UniqueEmails([devOpsOwner, .. approvers]);
        var cc = UniqueEmails(notifyUsers).Except(to, StringComparer.OrdinalIgnoreCase).ToList();

        if (to.Count == 0 && cc.Count == 0)
            return null;

        var reviewUrl = ReviewUrl(product, release);
        var subject = SingleLine(
            $"Approval needed: {product.Name} {release.Version} \u2192 {environment.Name}");

        var body = new StringBuilder();
        body.Append("<p style=\"margin:0 0 12px;\">Hi team,</p>");
        body.Append(
            "<p style=\"margin:0 0 18px;\">" +
            $"<strong>{Escape(requestedBy.Name)}</strong> requested approval for a " +
            $"<strong>{Escape(DeploymentTypeLabel(request.DeploymentType).ToLowerInvariant())}</strong> of " +
            $"<strong>{Escape(product.Name)} {Escape(release.Version)}</strong> to " +
            $"<strong>{Escape(environment.Name)}</strong>.</p>");

        body.Append(StartInfoTable());
        body.Append(InfoRow("Product", Escape(product.Name)));
        body.Append(InfoRow("Release", $"{Escape(release.Version)} \u2013 {Escape(release.Title)}"));
        body.Append(InfoRow("Environment", Escape(environment.Name)));
        body.Append(InfoRow("Services", Escape(ServiceSummary(serviceEntries))));
        body.Append(InfoRow("Deployment type", Escape(DeploymentTypeLabel(request.DeploymentType))));
        body.Append(InfoRow(
            "Technology areas",
            request.Technologies.Count == 0 ? "Not specified" : Escape(string.Join(", ", request.Technologies))));
        body.Append(InfoRow("Scheduled", Escape(FormatDate(request.ScheduledAt))));
        body.Append(InfoRow("Requested by", Escape(requestedBy.Name)));
        body.Append(InfoRow("DevOps owner", Escape(devOpsOwner?.Name ?? "Unassigned")));
        body.Append(EndInfoTable());

        body.Append("<h2 style=\"margin:0 0 8px;font-size:15px;\">Services in this deployment</h2>");
        body.Append(ServiceList(serviceEntries));

        body.Append("<h2 style=\"margin:20px 0 8px;font-size:15px;\">Deployment details</h2>");
        body.Append(
            "<div style=\"margin:0 0 20px;padding:14px 16px;background:#f8fafc;border:1px solid #e2e8f0;border-radius:10px;\">" +
            (string.IsNullOrWhiteSpace(sanitizer.Sanitize(request.NotesHtml))
                ? "<p style=\"margin:0;color:#64748b;\">No deployment notes were provided.</p>"
                : sanitizer.Sanitize(request.NotesHtml)) +
            "</div>");

        body.Append("<h2 style=\"margin:0 0 8px;font-size:15px;\">Worked on this deployment</h2>");
        body.Append(TeamList(contributors));

        if (request.PreflightChecks.Count > 0)
        {
            body.Append("<h2 style=\"margin:20px 0 8px;font-size:15px;\">Pre-deployment checks</h2>");
            body.Append("<ul style=\"margin:8px 0 0;padding-left:20px;\">");
            foreach (var check in request.PreflightChecks)
                body.Append($"<li style=\"margin:0 0 4px;\">{Escape(check)}</li>");
            body.Append("</ul>");
        }

        body.Append("<h2 style=\"margin:20px 0 8px;font-size:15px;\">Approvers</h2>");
        body.Append(TeamList(approvers.Select(user => (
            user.Name,
            team.FirstOrDefault(entry => entry.User.Id == user.Id).Role ?? "Approver",
            user.Email))));

        body.Append("<h2 style=\"margin:20px 0 8px;font-size:15px;\">Product deployment team</h2>");
        body.Append(TeamList(team.Select(entry => (entry.User.Name, entry.Role, entry.User.Email))));

        body.Append(
            $"<p style=\"margin:22px 0 0;\"><a href=\"{Escape(reviewUrl)}\" style=\"display:inline-block;background:#1d4ed8;color:#ffffff;text-decoration:none;padding:11px 18px;border-radius:8px;font-weight:600;\">Review and approve in ReleaseForge</a></p>");
        body.Append(
            $"<p style=\"margin:14px 0 0;color:{Muted};font-size:12px;\">Or open {Escape(reviewUrl)}</p>");

        var footer =
            $"Sent to {to.Count} recipient{(to.Count == 1 ? string.Empty : "s")}" +
            (cc.Count > 0 ? $" and {cc.Count} in copy" : string.Empty) +
            $". Replies go to {Escape(requestedBy.Email)}.";

        var html = Layout("Deployment approval required", subject, body.ToString(), footer);

        var text = BuildText(
            [
                "Deployment approval required",
                string.Empty,
                $"Product: {product.Name}",
                $"Release: {release.Version} \u2013 {release.Title}",
                $"Environment: {environment.Name}",
                "Services:",
                ServiceText(serviceEntries),
                $"Deployment type: {DeploymentTypeLabel(request.DeploymentType)}",
                $"Technology areas: {string.Join(", ", request.Technologies)}",
                $"Scheduled: {FormatDate(request.ScheduledAt)}",
                $"Requested by: {requestedBy.Name} ({requestedBy.Email})",
                $"DevOps owner: {devOpsOwner?.Name ?? "Unassigned"}",
                string.Empty,
                "Deployment details:",
                PlainText(sanitizer.Sanitize(request.NotesHtml)),
                string.Empty,
                $"Review: {reviewUrl}"
            ]);

        return new EmailMessage(
            "deployment_approval",
            product.Id,
            request.Id,
            to,
            cc,
            subject,
            html,
            text);
    }

    public EmailMessage? BuildDecision(
        DeploymentRequest request,
        Product product,
        Release release,
        DeploymentEnvironment environment,
        IReadOnlyCollection<Service> services,
        IReadOnlyList<DirectoryUser> users)
    {
        var requestedBy = Find(users, request.RequestedById);
        var decidedBy = Find(users, request.DecidedById);
        if (requestedBy is null || decidedBy is null)
            return null;

        var approved = request.Status == "Approved";
        var devOpsOwner = Find(users, request.DevOpsOwnerId);
        var approvers = Resolve(users, request.ApproverIds);
        var notifyUsers = Resolve(users, request.NotifyUserIds);
        var contributors = ResolveContributors(request, users);
        var team = DeploymentTeam(product, services, release, request.ServiceIds, users);
        var serviceEntries = ServiceEntries(release, services, request.ServiceIds);

        var to = UniqueEmails([requestedBy, devOpsOwner, .. approvers]);
        var cc = UniqueEmails(notifyUsers).Except(to, StringComparer.OrdinalIgnoreCase).ToList();

        if (to.Count == 0 && cc.Count == 0)
            return null;

        var reviewUrl = ReviewUrl(product, release);
        var subject = SingleLine(
            $"Deployment {(approved ? "approved" : "rejected")}: {product.Name} {release.Version} \u2192 {environment.Name}");

        var body = new StringBuilder();
        body.Append("<p style=\"margin:0 0 12px;\">Hi team,</p>");
        body.Append(
            "<p style=\"margin:0 0 18px;\">" +
            $"<strong>{Escape(decidedBy.Name)}</strong> {(approved ? "approved" : "rejected")} the " +
            $"<strong>{Escape(DeploymentTypeLabel(request.DeploymentType).ToLowerInvariant())}</strong> of " +
            $"<strong>{Escape(product.Name)} {Escape(release.Version)}</strong> to " +
            $"<strong>{Escape(environment.Name)}</strong>.</p>");

        body.Append(
            $"<div style=\"margin:0 0 20px;padding:14px 16px;border-radius:10px;background:{(approved ? "#ecfdf5" : "#fef2f2")};border:1px solid {(approved ? "#a7f3d0" : "#fecaca")};color:{(approved ? "#065f46" : "#991b1b")};\">" +
            $"<strong>{(approved ? "Approved" : "Rejected")}</strong>" +
            $"<span style=\"color:#475569;\"> on {Escape(FormatDate(request.DecidedAt))}</span>");

        if (!string.IsNullOrWhiteSpace(request.DecisionNote))
            body.Append($"<p style=\"margin:8px 0 0;color:#334155;\">{Escape(request.DecisionNote)}</p>");

        body.Append("</div>");

        body.Append(StartInfoTable());
        body.Append(InfoRow("Product", Escape(product.Name)));
        body.Append(InfoRow("Release", $"{Escape(release.Version)} \u2013 {Escape(release.Title)}"));
        body.Append(InfoRow("Environment", Escape(environment.Name)));
        body.Append(InfoRow("Services", Escape(ServiceSummary(serviceEntries))));
        body.Append(InfoRow("Deployment type", Escape(DeploymentTypeLabel(request.DeploymentType))));
        body.Append(InfoRow(
            "Technology areas",
            request.Technologies.Count == 0 ? "Not specified" : Escape(string.Join(", ", request.Technologies))));
        body.Append(InfoRow("Requested by", Escape(requestedBy.Name)));
        body.Append(InfoRow("Decision by", Escape(decidedBy.Name)));
        body.Append(InfoRow("DevOps owner", Escape(devOpsOwner?.Name ?? "Unassigned")));
        body.Append(EndInfoTable());

        body.Append("<h2 style=\"margin:0 0 8px;font-size:15px;\">Services in this deployment</h2>");
        body.Append(ServiceList(serviceEntries));

        body.Append("<h2 style=\"margin:20px 0 8px;font-size:15px;\">Deployment details</h2>");
        body.Append(
            "<div style=\"margin:0 0 20px;padding:14px 16px;background:#f8fafc;border:1px solid #e2e8f0;border-radius:10px;\">" +
            (string.IsNullOrWhiteSpace(sanitizer.Sanitize(request.NotesHtml))
                ? "<p style=\"margin:0;color:#64748b;\">No deployment notes were provided.</p>"
                : sanitizer.Sanitize(request.NotesHtml)) +
            "</div>");

        body.Append("<h2 style=\"margin:0 0 8px;font-size:15px;\">Worked on this deployment</h2>");
        body.Append(TeamList(contributors));

        if (request.PreflightChecks.Count > 0)
        {
            body.Append("<h2 style=\"margin:20px 0 8px;font-size:15px;\">Pre-deployment checks</h2>");
            body.Append("<ul style=\"margin:8px 0 0;padding-left:20px;\">");
            foreach (var check in request.PreflightChecks)
                body.Append($"<li style=\"margin:0 0 4px;\">{Escape(check)}</li>");
            body.Append("</ul>");
        }

        body.Append("<h2 style=\"margin:20px 0 8px;font-size:15px;\">Product deployment team</h2>");
        body.Append(TeamList(team.Select(entry => (entry.User.Name, entry.Role, entry.User.Email))));

        body.Append(
            $"<p style=\"margin:22px 0 0;\"><a href=\"{Escape(reviewUrl)}\" style=\"display:inline-block;background:#1d4ed8;color:#ffffff;text-decoration:none;padding:11px 18px;border-radius:8px;font-weight:600;\">Open deployment in ReleaseForge</a></p>");

        var html = Layout(
            $"Deployment {(approved ? "approved" : "rejected")}",
            subject,
            body.ToString(),
            "Sent to the requester, DevOps owner and approvers.");

        var text = BuildText(
            [
                $"Deployment {(approved ? "approved" : "rejected")}",
                string.Empty,
                $"Product: {product.Name}",
                $"Release: {release.Version} \u2013 {release.Title}",
                $"Environment: {environment.Name}",
                "Services:",
                ServiceText(serviceEntries),
                $"Deployment type: {DeploymentTypeLabel(request.DeploymentType)}",
                $"Technology areas: {string.Join(", ", request.Technologies)}",
                $"Requested by: {requestedBy.Name} ({requestedBy.Email})",
                $"Decision by: {decidedBy.Name} ({decidedBy.Email})",
                request.DecisionNote is null ? string.Empty : $"Decision note: {request.DecisionNote}",
                string.Empty,
                "Deployment details:",
                PlainText(sanitizer.Sanitize(request.NotesHtml)),
                string.Empty,
                $"Review: {reviewUrl}"
            ]);

        return new EmailMessage(
            "deployment_decision",
            product.Id,
            request.Id,
            to,
            cc,
            subject,
            html,
            text);
    }

    private string ReviewUrl(Product product, Release release) =>
        $"{settings.PublicBaseUrl.TrimEnd('/')}/releases/{product.Id}/{release.Id}";

    private static DirectoryUser? Find(IReadOnlyList<DirectoryUser> users, Guid? id) =>
        id is null ? null : users.FirstOrDefault(user => user.Id == id.Value);

    private static List<DirectoryUser> Resolve(IReadOnlyList<DirectoryUser> users, IEnumerable<Guid> ids)
    {
        var result = new List<DirectoryUser>();
        var seen = new HashSet<Guid>();

        foreach (var id in ids)
        {
            if (!seen.Add(id))
                continue;

            var user = users.FirstOrDefault(candidate => candidate.Id == id);
            if (user is not null)
                result.Add(user);
        }

        return result;
    }

    private static List<string> UniqueEmails(IEnumerable<DirectoryUser?> users)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var user in users)
        {
            if (user is null || string.IsNullOrWhiteSpace(user.Email))
                continue;

            var email = SingleLine(user.Email);
            if (seen.Add(email))
                result.Add(email);
        }

        return result;
    }

    private static List<(string Name, string Role, string Email)> ResolveContributors(
        DeploymentRequest request,
        IReadOnlyList<DirectoryUser> users)
    {
        var result = new List<(string, string, string)>();
        var seen = new HashSet<Guid>();

        foreach (var contributor in request.Contributors)
        {
            if (!seen.Add(contributor.UserId))
                continue;

            var user = Find(users, contributor.UserId);
            if (user is not null)
                result.Add((user.Name, contributor.Role, user.Email));
        }

        return result;
    }

    private static List<(DirectoryUser User, string Role)> DeploymentTeam(
        Product product,
        IReadOnlyCollection<Service> services,
        Release release,
        IReadOnlyCollection<Guid> requestServiceIds,
        IReadOnlyList<DirectoryUser> users)
    {
        var result = new List<(DirectoryUser, string)>();
        var seen = new HashSet<Guid>();

        void Add(Guid? userId, string role)
        {
            if (userId is null || !seen.Add(userId.Value))
                return;

            var user = Find(users, userId);
            if (user is not null)
                result.Add((user, role));
        }

        Add(product.DevOpsOwnerId, "DevOps");

        foreach (var member in product.Members)
            Add(member.UserId, member.Role);

        foreach (var service in services.Where(service => requestServiceIds.Contains(service.Id)))
        {
            Add(service.DevOpsOwnerId, "DevOps");

            foreach (var member in service.Members)
                Add(member.UserId, member.Role);
        }

        return result;
    }

    private static List<(Service Service, string Version)> ServiceEntries(
        Release release,
        IReadOnlyCollection<Service> services,
        IReadOnlyCollection<Guid> requestServiceIds)
    {
        var result = new List<(Service, string)>();

        foreach (var item in release.Items.Where(item => requestServiceIds.Contains(item.ServiceId)))
        {
            var service = services.FirstOrDefault(candidate => candidate.Id == item.ServiceId);
            if (service is not null)
                result.Add((service, item.ServiceVersion));
        }

        return result;
    }

    private static string ServiceList(IReadOnlyCollection<(Service Service, string Version)> entries)
    {
        if (entries.Count == 0)
            return "<p style=\"margin:0;color:#64748b;\">No services selected.</p>";

        var body = new StringBuilder("<ul style=\"margin:8px 0 0;padding-left:20px;\">");

        foreach (var (service, version) in entries)
        {
            body.Append(
                $"<li style=\"margin:0 0 4px;\"><strong>{Escape(service.Name)}</strong> " +
                $"<span style=\"color:#64748b;\">({Escape(service.Kind.ToString())})</span> \u2013 " +
                $"<span style=\"font-family:monospace;\">{Escape(version)}</span></li>");
        }

        body.Append("</ul>");
        return body.ToString();
    }

    private static string ServiceSummary(IReadOnlyCollection<(Service Service, string Version)> entries) =>
        entries.Count == 0
            ? "Not specified"
            : string.Join(", ", entries.Select(entry => $"{entry.Service.Name} {entry.Version}"));

    private static string ServiceText(IReadOnlyCollection<(Service Service, string Version)> entries) =>
        entries.Count == 0
            ? "- Not specified"
            : string.Join(
                "\n",
                entries.Select(entry => $"- {entry.Service.Name} ({entry.Service.Kind}) \u2013 {entry.Version}"));

    private static string TeamList(IEnumerable<(string Name, string Role, string Email)> team)
    {
        var entries = team.ToList();
        if (entries.Count == 0)
            return "<p style=\"margin:0;color:#64748b;\">No team members assigned.</p>";

        var body = new StringBuilder("<ul style=\"margin:8px 0 0;padding-left:20px;\">");

        foreach (var (name, role, email) in entries)
        {
            body.Append(
                $"<li style=\"margin:0 0 4px;\"><strong>{Escape(name)}</strong> \u2013 {Escape(role)} " +
                $"<span style=\"color:#64748b;\">({Escape(email)})</span></li>");
        }

        body.Append("</ul>");
        return body.ToString();
    }

    private static string StartInfoTable() =>
        $"<table style=\"width:100%;border-collapse:collapse;margin:0 0 20px;border-top:1px solid {Border};\">";

    private static string EndInfoTable() => "</table>";

    private static string InfoRow(string label, string valueHtml) =>
        $"<tr><td style=\"width:170px;padding:6px 0;vertical-align:top;color:{Muted};font-size:13px;\">{Escape(label)}</td>" +
        $"<td style=\"padding:6px 0;vertical-align:top;color:#0f172a;font-size:13px;font-weight:600;\">{valueHtml}</td></tr>";

    private static string Layout(string title, string intro, string body, string footer) =>
        $"""
        <!doctype html>
        <html lang="en">
          <head>
            <meta charset="utf-8">
            <title>{Escape(title)}</title>
          </head>
          <body style="margin:0;padding:0;background:#f1f5f9;">
            <div style="display:none;max-height:0;overflow:hidden;opacity:0;">{Escape(intro)}</div>
            <div style="padding:28px 16px;font-family:{FontFamily};">
              <div style="max-width:640px;margin:0 auto;background:#ffffff;border:1px solid {Border};border-radius:14px;overflow:hidden;">
                <div style="background:#1d4ed8;padding:20px 28px;color:#ffffff;">
                  <p style="margin:0;font-size:12px;font-weight:600;letter-spacing:0.12em;text-transform:uppercase;opacity:0.8;">ReleaseForge</p>
                  <h1 style="margin:6px 0 0;font-size:21px;line-height:1.3;">{Escape(title)}</h1>
                </div>
                <div style="padding:26px 28px;color:#0f172a;font-size:14px;line-height:1.65;">
                  {body}
                </div>
                <div style="padding:16px 28px;background:#f8fafc;border-top:1px solid {Border};color:{Muted};font-size:12px;line-height:1.6;">
                  {footer}
                </div>
              </div>
            </div>
          </body>
        </html>
        """;

    private static string BuildText(IEnumerable<string> lines) =>
        string.Join("\n", lines.Where(line => line is not null));

    private static string DeploymentTypeLabel(string deploymentType)
    {
        if (string.IsNullOrWhiteSpace(deploymentType))
            return "Application";

        return deploymentType.Trim() switch
        {
            "Application" => "Application",
            "Infrastructure" => "Infrastructure",
            "Database" => "Database",
            "Configuration" => "Configuration",
            _ => deploymentType.Trim()
        };
    }

    private static string FormatDate(DateTime? value) =>
        value is null
            ? "Not scheduled"
            : value.Value.ToUniversalTime().ToString("ddd, MMM d, yyyy HH:mm 'UTC'");

    private static string PlainText(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return "No deployment notes were provided.";

        var text = WebUtility.HtmlDecode(HtmlTag.Replace(html, " "));
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

    private static string Escape(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string SingleLine(string value) =>
        Regex.Replace(value, @"[\r\n\t]+", " ").Trim();
}
