using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class AttachmentDownloadTests
{
    private static byte[] Png() => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];
    private static byte[] Jpeg() => [0xFF, 0xD8, 0xFF, 0xE0, 0x00];
    private static byte[] Pdf() => [.. "%PDF-1.7\n"u8];
    private static byte[] Zip() => [0x50, 0x4B, 0x03, 0x04, 0x14];
    private static byte[] Text() => [.. "hello\n"u8];
    private static byte[] Binary() => [0x4D, 0x5A, 0x90, 0x00, 0x03];

    [Theory]
    [InlineData("image/png")]
    [InlineData("image/jpeg")]
    [InlineData("application/pdf")]
    [InlineData("application/zip")]
    [InlineData("text/plain")]
    public void ResolveContentType_UsesTheTypeDetectedFromTheBytes(string canonicalType)
    {
        var bytes = canonicalType switch
        {
            "image/png" => Png(),
            "image/jpeg" => Jpeg(),
            "application/pdf" => Pdf(),
            "application/zip" => Zip(),
            _ => Text()
        };

        // The stored header lies; the bytes decide what the browser receives.
        var content = new AttachmentContent("file.bin", "text/html", bytes.LongLength, bytes);

        Assert.Equal(canonicalType, AttachmentDownload.ResolveContentType(content));
    }

    [Fact]
    public void ResolveContentType_FallsBackToOctetStreamForUnknownBytes()
    {
        var content = new AttachmentContent("run.exe", "text/html", 5, Binary());

        Assert.Equal("application/octet-stream", AttachmentDownload.ResolveContentType(content));
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData("..\\..\\windows\\system32\\report.pdf", "report.pdf")]
    [InlineData("C:\\Users\\Raj\\shot.png", "shot.png")]
    [InlineData("/var/tmp/notes.txt", "notes.txt")]
    [InlineData("bad\"name\r\n.txt", "bad_name.txt")]
    [InlineData("<script>.txt", "_script_.txt")]
    [InlineData("   ...   ", "attachment")]
    [InlineData("", "attachment")]
    public void SanitizeFileName_ReducesTheNameToASafeLeaf(string input, string expected)
    {
        Assert.Equal(expected, AttachmentDownload.SanitizeFileName(input));
    }

    [Fact]
    public void SanitizeFileName_TruncatesLongNamesButKeepsTheExtension()
    {
        var sanitized = AttachmentDownload.SanitizeFileName(new string('a', 300) + ".pdf");

        Assert.True(sanitized.Length <= 200);
        Assert.EndsWith(".pdf", sanitized);
    }

    [Theory]
    [InlineData("page.html", "text/html")]
    [InlineData("page.htm", "text/html")]
    [InlineData("icon.svg", "image/svg+xml")]
    [InlineData("image.svg", "image/png")]
    public void HtmlAndSvg_AreNotInTheAttachmentAllowlist(string fileName, string contentType)
    {
        var error = AttachmentPolicy.Validate(
            fileName,
            contentType,
            10,
            TrackerAttachmentSettings.Default);

        Assert.NotNull(error);
        Assert.False(AttachmentPolicy.MatchesSignature(fileName, contentType, Text()));
    }
}
