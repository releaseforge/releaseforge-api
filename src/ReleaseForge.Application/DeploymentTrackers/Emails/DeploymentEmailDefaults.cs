namespace ReleaseForge.Application.DeploymentTrackers.Emails;

/// <summary>
/// Recipients copied onto a new tracker when the request does not name any. Read from
/// configuration per environment.
/// </summary>
public sealed record DeploymentEmailDefaults(
    IReadOnlyList<string> To,
    IReadOnlyList<string> Cc)
{
    public static DeploymentEmailDefaults Empty { get; } = new([], []);
}
