namespace ReleaseForge.Api.Auth;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";
    public const int MinimumSecretLength = 32;

    /// <summary>Value shipped in appsettings.json for local development only.</summary>
    public const string DevelopmentSecret = "releaseforge-super-secret-key-that-is-at-least-32-chars!";

    public string Secret { get; set; } = string.Empty;
    public string Issuer { get; set; } = "ReleaseForge";
    public string Audience { get; set; } = "ReleaseForge";
    public int ExpirationInMinutes { get; set; } = 60;
}
