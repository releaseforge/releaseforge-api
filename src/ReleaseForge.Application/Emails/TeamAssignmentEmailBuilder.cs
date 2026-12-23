using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Application.Ports;
using ReleaseForge.Domain.Entities;

namespace ReleaseForge.Application.Emails;

/// <summary>
/// Builds product and service team-assignment notifications on the server. Names, roles,
/// emails and repository details are HTML-escaped here, so the web client never has to
/// compose an email body to put in the history.
/// </summary>
public sealed class TeamAssignmentEmailBuilder(DeploymentEmailSettings settings)
{
    private static readonly Regex LineBreaks = new(@"[\r\n\t]+", RegexOptions.Compiled);

    public EmailMessage? BuildForProduct(Product product, IReadOnlyList<DirectoryUser> users)
    {
        var owner = Find(users, product.DevOpsOwnerId);
        var entries = ResolveEntries(product.Members.Select(member => (member.UserId, member.Role)), product.DevOpsOwnerId, users);
        return Build(product, null, owner, entries);
    }

    public EmailMessage? BuildForService(Product product, Service service, IReadOnlyList<DirectoryUser> users)
    {
        var owner = Find(users, service.DevOpsOwnerId ?? product.DevOpsOwnerId);
        var entries = ResolveEntries(service.Members.Select(member => (member.UserId, member.Role)), service.DevOpsOwnerId, users);
        return Build(product, service, owner, entries);
    }

    private EmailMessage? Build(
        Product product,
        Service? service,
        DirectoryUser? devOpsOwner,
        IReadOnlyList<(DirectoryUser User, string Role)> entries)
    {
        var to = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.User.Email))
                continue;

            var email = SingleLine(entry.User.Email);
            if (seen.Add(email))
                to.Add(email);
        }

        if (to.Count == 0)
            return null;

        var baseUrl = settings.PublicBaseUrl.TrimEnd('/');
        var productUrl = $"{baseUrl}/products/{product.Id}";
        var serviceUrl = service is null ? productUrl : $"{baseUrl}/services/{service.Id}";
        var teamName = SingleLine(service is null ? product.Name : $"{product.Name} \u2013 {service.Name}");
        var subject = SingleLine($"You're on the {teamName} deployment team");

        var body = new StringBuilder();
        body.Append("<p style=\"margin:0 0 12px;\">Hi team,</p>");
        body.Append(
            $"<p style=\"margin:0 0 18px;\"><strong>{Escape(teamName)}</strong> is ready for release work in ReleaseForge." +
            (devOpsOwner is null
                ? string.Empty
                : $" <strong>{Escape(devOpsOwner.Name)}</strong> is the DevOps owner for deployments.") +
            "</p>");

        body.Append("<table style=\"width:100%;border-collapse:collapse;margin:0 0 20px;border-top:1px solid #e2e8f0;\">");
        body.Append(InfoRow("Product", Escape(product.Name)));
        if (service is not null)
        {
            body.Append(InfoRow("Service", Escape($"{service.Name} ({service.Kind})")));
        }
        body.Append(InfoRow("DevOps owner", Escape(devOpsOwner?.Name ?? "Unassigned")));
        if (service is not null)
        {
            body.Append(InfoRow("Repository", Escape(service.RepositoryUrl ?? "Not set")));
            body.Append(InfoRow("Default branch", Escape(service.DefaultBranch ?? "Not set")));
        }
        body.Append("</table>");

        body.Append("<h2 style=\"margin:0 0 8px;font-size:15px;\">Team assignments</h2>");
        body.Append(TeamList(entries));

        body.Append(
            $"<p style=\"margin:22px 0 0;\"><a href=\"{Escape(serviceUrl)}\" style=\"display:inline-block;background:#1d4ed8;color:#ffffff;text-decoration:none;padding:11px 18px;border-radius:8px;font-weight:600;\">Open {(service is null ? "product" : "service")} in ReleaseForge</a></p>");

        var footer = $"Sent to {to.Count} team member{(to.Count == 1 ? string.Empty : "s")}.";
        var html = Layout(
            "Team assigned",
            subject,
            body.ToString(),
            Escape(footer));

        var text = new StringBuilder();
        text.AppendLine($"Team assigned: {teamName}");
        text.AppendLine();
        text.AppendLine($"Product: {product.Name}");
        if (service is not null)
        {
            text.AppendLine($"Service: {service.Name} ({service.Kind})");
        }
        text.AppendLine($"DevOps owner: {devOpsOwner?.Name ?? "Unassigned"}");
        if (service is not null)
        {
            text.AppendLine($"Repository: {service.RepositoryUrl ?? "Not set"}");
            text.AppendLine($"Default branch: {service.DefaultBranch ?? "Not set"}");
        }
        text.AppendLine("Team:");
        foreach (var (user, role) in entries)
            text.AppendLine($"- {user.Name} \u2013 {role} ({user.Email})");
        text.AppendLine();
        text.AppendLine($"Open: {serviceUrl}");

        return new EmailMessage(
            "team_assignment",
            product.Id,
            null,
            to,
            [],
            subject,
            html,
            text.ToString());
    }

    private static List<(DirectoryUser User, string Role)> ResolveEntries(
        IEnumerable<(Guid UserId, string Role)> members,
        Guid? ownerId,
        IReadOnlyList<DirectoryUser> users)
    {
        var result = new List<(DirectoryUser, string)>();
        var seen = new HashSet<Guid>();

        foreach (var (userId, role) in members)
        {
            if (userId == Guid.Empty || !seen.Add(userId))
                continue;

            var user = users.FirstOrDefault(candidate => candidate.Id == userId);
            if (user is not null)
                result.Add((user, role));
        }

        if (ownerId is { } id && id != Guid.Empty && seen.Add(id))
        {
            var owner = users.FirstOrDefault(candidate => candidate.Id == id);
            if (owner is not null)
                result.Insert(0, (owner, "DevOps"));
        }

        return result;
    }

    private static DirectoryUser? Find(IReadOnlyList<DirectoryUser> users, Guid? id) =>
        id is null ? null : users.FirstOrDefault(user => user.Id == id.Value);

    private static string TeamList(IReadOnlyList<(DirectoryUser User, string Role)> team)
    {
        if (team.Count == 0)
            return "<p style=\"margin:0;color:#64748b;\">No team members assigned.</p>";

        var body = new StringBuilder("<ul style=\"margin:8px 0 0;padding-left:20px;\">");
        foreach (var (user, role) in team)
        {
            body.Append(
                $"<li style=\"margin:0 0 4px;\"><strong>{Escape(user.Name)}</strong> \u2013 {Escape(role)} " +
                $"<span style=\"color:#64748b;\">({Escape(user.Email)})</span></li>");
        }
        body.Append("</ul>");
        return body.ToString();
    }

    private static string InfoRow(string label, string valueHtml) =>
        $"<tr><td style=\"width:170px;padding:6px 0;vertical-align:top;color:#64748b;font-size:13px;\">{Escape(label)}</td>" +
        $"<td style=\"padding:6px 0;vertical-align:top;color:#0f172a;font-size:13px;font-weight:600;\">{valueHtml}</td></tr>";

    private static string Layout(string title, string intro, string body, string footer) =>
        $"""
        <!doctype html>
        <html lang="en">
          <head><meta charset="utf-8"><title>{Escape(title)}</title></head>
          <body style="margin:0;padding:0;background:#f1f5f9;">
            <div style="display:none;max-height:0;overflow:hidden;opacity:0;">{Escape(intro)}</div>
            <div style="padding:28px 16px;font-family:'Segoe UI',Arial,sans-serif;">
              <div style="max-width:640px;margin:0 auto;background:#ffffff;border:1px solid #e2e8f0;border-radius:14px;overflow:hidden;">
                <div style="background:#1d4ed8;padding:20px 28px;color:#ffffff;">
                  <p style="margin:0;font-size:12px;font-weight:600;letter-spacing:0.12em;text-transform:uppercase;opacity:0.8;">ReleaseForge</p>
                  <h1 style="margin:6px 0 0;font-size:21px;line-height:1.3;">{Escape(title)}</h1>
                </div>
                <div style="padding:26px 28px;color:#0f172a;font-size:14px;line-height:1.65;">
                  {body}
                </div>
                <div style="padding:16px 28px;background:#f8fafc;border-top:1px solid #e2e8f0;color:#64748b;font-size:12px;line-height:1.6;">
                  {footer}
                </div>
              </div>
            </div>
          </body>
        </html>
        """;

    private static string Escape(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string SingleLine(string value) => LineBreaks.Replace(value, " ").Trim();
}
