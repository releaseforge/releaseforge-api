using System.Text.RegularExpressions;
using ReleaseForge.Application.Common.Exceptions;

namespace ReleaseForge.Application.DeploymentTrackers;

/// <summary>Guard rails on rich text before it reaches the sanitizer and the database.</summary>
internal static class TrackerContentLimits
{
    public const int MaxDetailsHtmlLength = 200_000;
    public const int MaxNotesLength = 10_000;

    /// <summary>
    /// Largest decoded raster image allowed inline in rich text. A 128 KB image is roughly
    /// 175k base64 characters, so it still fits inside <see cref="MaxDetailsHtmlLength"/>.
    /// Bigger images belong in attachments.
    /// </summary>
    public const int MaxInlineImageBytes = 128 * 1024;

    public const string InlineImageTooLargeMessage =
        "An inline image is too large. Upload it as an attachment instead.";

    private static readonly Regex DataImage = new(
        @"data:image/[a-z0-9.+-]+;base64,(?<data>[A-Za-z0-9+/=\s]+)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Checks the sanitized rich text length and each base64 data: image payload. The payload
    /// is measured as the decoded bytes it represents, so whitespace and base64 overhead do
    /// not decide whether an image is accepted.
    /// </summary>
    public static string? GetRichTextError(string? html, int maxLength = MaxDetailsHtmlLength)
    {
        if (string.IsNullOrEmpty(html))
            return null;

        // Images are measured first so an oversized image always gets the actionable
        // "upload it as an attachment" message rather than the generic length error.
        foreach (Match match in DataImage.Matches(html))
        {
            var payload = Regex.Replace(match.Groups["data"].Value, @"\s+", string.Empty);
            var padding = payload.EndsWith("==", StringComparison.Ordinal)
                ? 2
                : payload.EndsWith('=') ? 1 : 0;
            var decodedBytes = ((long)payload.Length * 3 / 4) - padding;

            if (decodedBytes > MaxInlineImageBytes)
                return InlineImageTooLargeMessage;
        }

        if (html.Length > maxLength)
            return $"The formatted content cannot exceed {maxLength} characters.";

        return null;
    }

    public static void EnsureRichText(string? html, string fieldName, int maxLength = MaxDetailsHtmlLength)
    {
        var error = GetRichTextError(html, maxLength);

        if (error is not null)
            throw new ValidationException(fieldName, error);
    }
}
