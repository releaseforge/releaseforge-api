namespace ReleaseForge.Application.DeploymentTrackers.Attachments;

/// <summary>
/// Extension, content-type and magic-byte rules for tracker attachments. A file must pass
/// all three: an allowed extension, a declared content type allowed for that extension, and
/// bytes whose signature actually identifies that kind of file. The client header alone is
/// never trusted to decide what a file is.
/// </summary>
internal static class AttachmentPolicy
{
    private enum AttachmentKind
    {
        Unknown,
        Png,
        Jpeg,
        Pdf,
        Zip,
        Text
    }

    private sealed record ExtensionRule(string[] ContentTypes, AttachmentKind[] Kinds);

    /// <summary>Extensions that are never accepted, even if a content type lies about them.</summary>
    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "exe", "dll", "com", "msi", "msp", "scr", "cpl", "hta", "reg", "lnk", "app", "bin",
        "bat", "cmd", "ps1", "psm1", "vbs", "vbe", "js", "jse", "wsf", "wsh", "sh", "bash",
        "jar", "class", "apk", "iso", "img", "so", "py", "rb", "pl", "php",
        // Active web content: the download endpoint never serves these as documents.
        "html", "htm", "xhtml", "svg"
    };

    /// <summary>
    /// Allowlist: each extension maps to the content types a browser may send and the magic
    /// byte kinds the content must actually match.
    /// </summary>
    private static readonly Dictionary<string, ExtensionRule> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["png"] = new(["image/png"], [AttachmentKind.Png]),
        ["jpg"] = new(["image/jpeg"], [AttachmentKind.Jpeg]),
        ["jpeg"] = new(["image/jpeg"], [AttachmentKind.Jpeg]),
        ["pdf"] = new(["application/pdf"], [AttachmentKind.Pdf]),
        ["txt"] = new(["text/plain", "application/octet-stream"], [AttachmentKind.Text]),
        ["log"] = new(["text/plain", "application/octet-stream"], [AttachmentKind.Text]),
        ["csv"] = new(
            ["text/csv", "application/csv", "application/vnd.ms-excel", "text/plain", "application/octet-stream"],
            [AttachmentKind.Text]),
        ["xlsx"] = new(
            ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "application/zip"],
            [AttachmentKind.Zip]),
        ["docx"] = new(
            ["application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/zip"],
            [AttachmentKind.Zip]),
        ["zip"] = new(
            ["application/zip", "application/x-zip-compressed", "application/octet-stream"],
            [AttachmentKind.Zip])
    };

    private static readonly HashSet<string> ImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png", "image/jpeg"
    };

    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegMagic = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PdfMagic = "%PDF-"u8.ToArray();

    public static bool IsImage(string? contentType) =>
        !string.IsNullOrWhiteSpace(contentType) && ImageContentTypes.Contains(Normalize(contentType));

    /// <summary>Returns an error message, or null when the file metadata is acceptable.</summary>
    public static string? Validate(string? fileName, string? contentType, long sizeBytes, TrackerAttachmentSettings settings)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "A file name is required.";

        if (sizeBytes <= 0)
            return "The file is empty.";

        if (sizeBytes > settings.MaxFileSizeBytes)
            return $"The file exceeds {settings.MaxFileSizeBytes / (1024 * 1024)} MB.";

        var extension = ExtensionOf(fileName);
        if (extension.Length == 0)
            return "The file has no extension.";

        if (BlockedExtensions.Contains(extension))
            return $".{extension} files are blocked for security reasons. Upload a document or image instead (PNG, JPEG, PDF, TXT, LOG, CSV, XLSX, DOCX or ZIP).";

        if (!AllowedExtensions.TryGetValue(extension, out var rule))
            return $".{extension} files are not supported. Allowed types: PNG, JPEG, PDF, TXT, LOG, CSV, XLSX, DOCX and ZIP.";

        if (string.IsNullOrWhiteSpace(contentType))
            return "The file content type is required.";

        var normalized = Normalize(contentType);
        if (!rule.ContentTypes.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            return $"The content type {normalized} does not match a .{extension} file.";

        return null;
    }

    /// <summary>
    /// Checks the bytes themselves against the allowlist signature for the file's extension.
    /// A renamed executable cannot ride in on an allowed extension, and a text extension
    /// cannot hide a PNG, PDF, archive or other binary payload.
    /// </summary>
    public static bool MatchesSignature(string? fileName, ReadOnlySpan<byte> content)
    {
        var extension = ExtensionOf(fileName ?? string.Empty);

        if (!AllowedExtensions.TryGetValue(extension, out var rule))
            return false;

        var kind = DetectKind(content);
        return kind != AttachmentKind.Unknown && rule.Kinds.Contains(kind);
    }

    /// <summary>
    /// Checks magic bytes as well as the declared content type, so the header and the actual
    /// bytes must both be allowed for the extension.
    /// </summary>
    public static bool MatchesSignature(string? fileName, string? contentType, ReadOnlySpan<byte> content)
    {
        var extension = ExtensionOf(fileName ?? string.Empty);

        if (!AllowedExtensions.TryGetValue(extension, out var rule) || string.IsNullOrWhiteSpace(contentType))
            return false;

        var normalized = Normalize(contentType);
        if (!rule.ContentTypes.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            return false;

        var kind = DetectKind(content);
        return kind != AttachmentKind.Unknown && rule.Kinds.Contains(kind);
    }

    /// <summary>The canonical content type implied by the first bytes, or null when unknown.</summary>
    internal static string? DetectContentType(ReadOnlySpan<byte> content) =>
        DetectKind(content) switch
        {
            AttachmentKind.Png => "image/png",
            AttachmentKind.Jpeg => "image/jpeg",
            AttachmentKind.Pdf => "application/pdf",
            AttachmentKind.Zip => "application/zip",
            AttachmentKind.Text => "text/plain",
            _ => null
        };

    public static string ExtensionOf(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        return extension.Length > 1 ? extension[1..].ToLowerInvariant() : string.Empty;
    }

    private static AttachmentKind DetectKind(ReadOnlySpan<byte> content)
    {
        if (content.IsEmpty)
            return AttachmentKind.Unknown;

        if (content.StartsWith(PngMagic))
            return AttachmentKind.Png;

        if (content.StartsWith(JpegMagic))
            return AttachmentKind.Jpeg;

        if (content.StartsWith(PdfMagic))
            return AttachmentKind.Pdf;

        if (HasZipSignature(content))
            return AttachmentKind.Zip;

        return LooksLikeText(content) ? AttachmentKind.Text : AttachmentKind.Unknown;
    }

    private static bool HasZipSignature(ReadOnlySpan<byte> content) =>
        content.Length >= 4 &&
        content[0] == 0x50 &&
        content[1] == 0x4B &&
        ((content[2] == 0x03 && content[3] == 0x04) ||
         (content[2] == 0x05 && content[3] == 0x06) ||
         (content[2] == 0x07 && content[3] == 0x08));

    /// <summary>
    /// Text formats must be text: no NUL and no binary control characters. UTF-8 BOM and
    /// common whitespace controls (tab, newline, carriage return, form feed, escape for
    /// ANSI-coloured logs) are allowed.
    /// </summary>
    private static bool LooksLikeText(ReadOnlySpan<byte> content)
    {
        var start = content.Length >= 3 &&
                    content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF
            ? 3
            : 0;

        for (var index = start; index < content.Length; index++)
        {
            var value = content[index];

            if (value == 0x00 || value == 0x7F)
                return false;

            if (value < 0x20 && value is not (0x09 or 0x0A or 0x0D or 0x0C or 0x1B))
                return false;
        }

        return true;
    }

    private static string Normalize(string contentType)
    {
        var separator = contentType.IndexOf(';', StringComparison.Ordinal);
        return (separator >= 0 ? contentType[..separator] : contentType).Trim().ToLowerInvariant();
    }
}
