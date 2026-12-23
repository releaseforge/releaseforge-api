using System.Text.RegularExpressions;
using Ganss.Xss;
using ApplicationHtmlSanitizer = ReleaseForge.Application.Ports.IHtmlSanitizer;

namespace ReleaseForge.Infrastructure.Security;

/// <summary>
/// Allowlist sanitizer for rich text (tracker updates and deployment request notes). Only
/// the tags and attributes the editor emits and the email template can render survive;
/// scripts, styles, event handlers, javascript: URLs and non-image data: URLs do not.
/// </summary>
internal sealed class HtmlSanitizerService : ApplicationHtmlSanitizer
{
    /// <summary>Matches the editor's output (including its block/span fallbacks) plus img.</summary>
    private static readonly string[] AllowedTagNames =
    [
        "b", "i", "u", "strong", "em", "ul", "ol", "li",
        "a", "h3", "h4", "p", "div", "span", "blockquote", "br", "pre", "code", "img"
    ];

    private static readonly string[] AllowedAttributeNames =
    [
        "href", "title", "target", "rel", "src", "alt", "width", "height"
    ];

    /// <summary>
    /// data: is allowed only so inline raster images can survive; PostProcessDom removes it
    /// from every attribute except img src with a base64 png/jpeg/gif/webp payload.
    /// Relative URLs (for example /api/deployment-tracker/attachments/{id}/content) stay valid.
    /// </summary>
    private static readonly string[] AllowedSchemeNames = ["http", "https", "mailto", "data"];

    /// <summary>
    /// Attributes whose value is a URL. Passing a fresh options object resets every
    /// collection, so this list must be set explicitly: without it href and src are
    /// never checked and "javascript:" would survive.
    /// </summary>
    private static readonly string[] UriAttributeNames = ["href", "src"];

    /// <summary>Removes script and style blocks with their content before the allowlist pass.</summary>
    private static readonly Regex ScriptOrStyleBlock = new(
        @"<\s*(script|style)\b[^>]*>[\s\S]*?<\s*/\s*\1\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex AllowedDataImage = new(
        @"\Adata:image/(?:png|jpe?g|gif|webp);base64,[A-Za-z0-9+/=\s]+\z",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly HtmlSanitizer _sanitizer = CreateSanitizer();

    public string Sanitize(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        return _sanitizer.Sanitize(ScriptOrStyleBlock.Replace(html, string.Empty));
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer(new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(AllowedTagNames, StringComparer.OrdinalIgnoreCase),
            AllowedAttributes = new HashSet<string>(AllowedAttributeNames, StringComparer.OrdinalIgnoreCase),
            AllowedSchemes = new HashSet<string>(AllowedSchemeNames, StringComparer.OrdinalIgnoreCase),
            UriAttributes = new HashSet<string>(UriAttributeNames, StringComparer.OrdinalIgnoreCase),
            AllowedCssProperties = new HashSet<string>(),
            AllowDataAttributes = false
        })
        {
            // Keep the text of tags that are not on the list (for example <div> from editors)
            // instead of dropping their children with them.
            KeepChildNodes = true
        };

        sanitizer.PostProcessDom += (_, args) => RestrictDataUrls(args);

        return sanitizer;
    }

    private static void RestrictDataUrls(PostProcessDomEventArgs args)
    {
        foreach (var element in args.Document.QuerySelectorAll("*").ToList())
        {
            foreach (var attribute in element.Attributes.ToList())
            {
                var value = attribute.Value.Trim();
                if (!value.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                    continue;

                var isAllowedImage = string.Equals(element.LocalName, "img", StringComparison.OrdinalIgnoreCase) &&
                                     string.Equals(attribute.Name, "src", StringComparison.OrdinalIgnoreCase) &&
                                     AllowedDataImage.IsMatch(value);

                if (!isAllowedImage)
                    element.RemoveAttribute(attribute.Name);
            }
        }
    }
}
