using System.Text;
using System.Text.RegularExpressions;

namespace ReleaseForge.Application.DeploymentTrackers.Emails;

/// <summary>
/// Cuts rich text at a tag boundary and closes the elements it left open, so a truncated
/// update cannot break the layout of the surrounding mail.
/// </summary>
internal static class HtmlTruncator
{
    private static readonly Regex TagPattern = new(
        @"<(?<close>/)?(?<name>[a-zA-Z][a-zA-Z0-9]*)[^>]*>",
        RegexOptions.Compiled);

    private static readonly HashSet<string> VoidTags =
        new(StringComparer.OrdinalIgnoreCase) { "br", "img", "hr", "input", "meta", "link", "source" };

    public static (string Html, bool Truncated) Truncate(string? html, int maxLength)
    {
        if (string.IsNullOrEmpty(html) || html.Length <= maxLength)
            return (html ?? string.Empty, false);

        // Cut just before the tag that straddles the limit.
        var cut = html.LastIndexOf('<', maxLength - 1);
        if (cut <= 0)
            cut = maxLength;

        return (CloseOpenTags(html[..cut]) + "…", true);
    }

    private static string CloseOpenTags(string html)
    {
        var open = new Stack<string>();

        foreach (Match match in TagPattern.Matches(html))
        {
            var name = match.Groups["name"].Value;

            if (VoidTags.Contains(name))
                continue;

            if (!match.Groups["close"].Success)
            {
                open.Push(name);
                continue;
            }

            // Tolerate unbalanced input from the editor: drop entries up to the match.
            if (open.Count == 0)
                continue;

            if (string.Equals(open.Peek(), name, StringComparison.OrdinalIgnoreCase))
            {
                open.Pop();
                continue;
            }

            var depth = 0;
            foreach (var pending in open)
            {
                if (string.Equals(pending, name, StringComparison.OrdinalIgnoreCase))
                    break;

                depth++;
            }

            for (var index = 0; index <= depth && open.Count > 0; index++)
                open.Pop();
        }

        if (open.Count == 0)
            return html;

        var builder = new StringBuilder(html);
        foreach (var name in open)
            builder.Append("</").Append(name).Append('>');

        return builder.ToString();
    }
}
