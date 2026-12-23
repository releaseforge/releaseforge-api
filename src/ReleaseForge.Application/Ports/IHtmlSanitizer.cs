namespace ReleaseForge.Application.Ports;

/// <summary>Allowlist sanitizer for tracker rich text. Scripts, styles and event handlers never survive.</summary>
public interface IHtmlSanitizer
{
    string Sanitize(string? html);
}
