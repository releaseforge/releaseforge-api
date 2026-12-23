namespace ReleaseForge.Domain.Entities;

/// <summary>
/// A raster image embedded directly in a rich-text update. It travels with the queued mail
/// as a CID inline attachment so the mail client renders it without fetching anything.
/// </summary>
public sealed record EmailOutboxInlineImage(
    string ContentId,
    string ContentType,
    string FileName,
    byte[] Content);
