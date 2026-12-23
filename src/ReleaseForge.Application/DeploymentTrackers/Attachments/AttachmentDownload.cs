using System.Text;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.DeploymentTrackers.Attachments;

/// <summary>
/// Response rules for an attachment download. The type is derived from the stored bytes,
/// never from the client's upload header, and the filename is reduced to a safe leaf name
/// for the Content-Disposition header.
/// </summary>
public static class AttachmentDownload
{
    private const string FallbackContentType = "application/octet-stream";
    private const int MaxFileNameLength = 200;

    public static string ResolveContentType(AttachmentContent content) =>
        AttachmentPolicy.DetectContentType(content.Content) ?? FallbackContentType;

    public static string SanitizeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "attachment";

        // Strip any directory parts from either Windows or POSIX paths.
        var name = fileName.Replace('\\', '/');
        var slash = name.LastIndexOf('/');
        if (slash >= 0)
            name = name[(slash + 1)..];

        var builder = new StringBuilder(name.Length);

        foreach (var character in name)
        {
            if (char.IsControl(character) || character is '\u2028' or '\u2029')
                continue;

            if (char.IsLetterOrDigit(character) ||
                character is '.' or '_' or '-' or ' ' or '(' or ')')
            {
                builder.Append(character);
            }
            else
            {
                builder.Append('_');
            }
        }

        var sanitized = builder.ToString().Trim().Trim('.');

        if (sanitized.Length == 0)
            return "attachment";

        if (sanitized.Length > MaxFileNameLength)
        {
            var extension = Path.GetExtension(sanitized);
            if (extension.Length > 20)
                extension = string.Empty;

            sanitized = sanitized[..(MaxFileNameLength - extension.Length)] + extension;
        }

        return sanitized;
    }
}
