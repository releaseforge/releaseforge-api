using System.Text.RegularExpressions;

namespace ReleaseForge.Application.DeploymentTrackers.Attachments;

/// <summary>Finds the attachment ids referenced as images by sanitized rich text.</summary>
internal static partial class InlineImageScanner
{
    [GeneratedRegex(
        @"/api/deployment-tracker/attachments/([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})/content",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AttachmentUrl();

    public static List<Guid> FindAttachmentIds(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return [];

        var ids = new List<Guid>();

        foreach (Match match in AttachmentUrl().Matches(html))
        {
            if (Guid.TryParse(match.Groups[1].Value, out var id) && !ids.Contains(id))
                ids.Add(id);
        }

        return ids;
    }
}
