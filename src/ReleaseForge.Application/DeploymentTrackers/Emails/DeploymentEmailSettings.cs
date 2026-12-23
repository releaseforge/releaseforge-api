namespace ReleaseForge.Application.DeploymentTrackers.Emails;

/// <summary>
/// Mail configuration the builder needs. The SMTP credentials are deliberately not here:
/// the builder only composes HTML, the sender owns the connection.
/// </summary>
public sealed record DeploymentEmailSettings(
    string PublicBaseUrl,
    string MessageIdDomain,
    string FromAddress,
    string FromName,
    bool EmailOnEdit)
{
    /// <summary>Rich text above this size is cut at a tag boundary and linked instead.</summary>
    public const int DetailsTruncateAt = 20_000;

    public const string AutomationFooter = "This is an automated notification. Please do not reply to this email.";

    public const string DefaultMessageIdDomain = "releaseforge.local";

    public static DeploymentEmailSettings Default { get; } = new(
        PublicBaseUrl: "http://localhost:3000",
        MessageIdDomain: DefaultMessageIdDomain,
        FromAddress: "deployments@releaseforge.local",
        FromName: "ReleaseForge Deployments",
        EmailOnEdit: false);

    public string TrackerUrl(Guid trackerId) => $"{PublicBaseUrl.TrimEnd('/')}/deployment-tracker/{trackerId}";

    public string AbsoluteUrl(string relativePath) => $"{PublicBaseUrl.TrimEnd('/')}/{relativePath.TrimStart('/')}";
}
