namespace ReleaseForge.Application.DeploymentTrackers.Attachments;

public static class DeploymentTrackerPaths
{
    /// <summary>
    /// Attachment content route. DetailsHtml stores this relative path so the UI and the
    /// email builder can resolve it against their own base URL.
    /// </summary>
    public const string AttachmentContentTemplate = "/api/deployment-tracker/attachments/{0}/content";

    /// <summary>Prefix used to find inline images in stored rich text.</summary>
    public const string AttachmentContentPrefix = "/api/deployment-tracker/attachments/";

    public static string AttachmentContentUrl(Guid attachmentId) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, AttachmentContentTemplate, attachmentId);
}
