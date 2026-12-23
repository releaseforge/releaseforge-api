namespace ReleaseForge.Application.DeploymentTrackers.Attachments;

/// <summary>
/// Upload limits. Sizes and counts are configurable; the request ceiling is a constant
/// because it is applied as an attribute on the upload endpoint.
/// </summary>
public sealed record TrackerAttachmentSettings(long MaxFileSizeBytes, int MaxFilesPerUpdate)
{
    /// <summary>Hard cap for a single multipart request: five files plus form overhead.</summary>
    public const long MaxUploadRequestBytes = 32L * 1024 * 1024;

    public const long DefaultMaxFileSizeBytes = 5L * 1024 * 1024;
    public const int DefaultMaxFilesPerUpdate = 5;

    public static TrackerAttachmentSettings Default { get; } =
        new(DefaultMaxFileSizeBytes, DefaultMaxFilesPerUpdate);
}
