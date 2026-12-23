using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerUpdate;
using ReleaseForge.Application.DeploymentTrackers.Commands.UploadTrackerAttachment;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class AttachmentPolicyTests
{
    private static byte[] Png() => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static byte[] Jpeg() => [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];
    private static byte[] Pdf() => [.. "%PDF-1.7\n1 0 obj\n"u8];
    private static byte[] Zip() => [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00, 0x00, 0x00];
    private static byte[] Text() => [.. "hello,world\nline 2"u8];
    private static byte[] BinaryExe() => [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];
    private static byte[] NulText() => [0x61, 0x62, 0x00, 0x63];

    public static IEnumerable<object[]> AllowedFiles()
    {
        yield return new object[] { "shot.png", "image/png", Png(), "image/png" };
        yield return new object[] { "photo.jpg", "image/jpeg", Jpeg(), "image/jpeg" };
        yield return new object[] { "photo.jpeg", "image/jpeg", Jpeg(), "image/jpeg" };
        yield return new object[] { "report.pdf", "application/pdf", Pdf(), "application/pdf" };
        yield return new object[] { "notes.txt", "text/plain", Text(), "text/plain" };
        yield return new object[] { "pipeline.log", "text/plain", Text(), "text/plain" };
        yield return new object[] { "metrics.csv", "text/csv", Text(), "text/plain" };
        yield return new object[] { "rows.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", Zip(), "application/zip" };
        yield return new object[] { "doc.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", Zip(), "application/zip" };
        yield return new object[] { "bundle.zip", "application/zip", Zip(), "application/zip" };
        yield return new object[] { "scan.ZIP", "application/octet-stream", Zip(), "application/zip" };
        yield return new object[] { "readme.TXT", "application/octet-stream", Text(), "text/plain" };
    }

    [Theory]
    [MemberData(nameof(AllowedFiles))]
    public void AllowedFiles_PassMetadataAndMagicByteChecks(string fileName, string contentType, byte[] content, string detectedType)
    {
        var settings = TrackerAttachmentSettings.Default;

        Assert.Null(AttachmentPolicy.Validate(fileName, contentType, content.LongLength, settings));
        Assert.True(AttachmentPolicy.MatchesSignature(fileName, content));
        Assert.True(AttachmentPolicy.MatchesSignature(fileName, contentType, content));
        Assert.Equal(detectedType, AttachmentPolicy.DetectContentType(content));
    }

    [Theory]
    [InlineData("fake.png", "image/png", "pdf")]
    [InlineData("fake.jpg", "image/jpeg", "png")]
    [InlineData("fake.pdf", "application/pdf", "png")]
    [InlineData("fake.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", "text")]
    [InlineData("fake.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "png")]
    [InlineData("fake.zip", "application/zip", "png")]
    [InlineData("fake.txt", "text/plain", "png")]
    [InlineData("fake.log", "text/plain", "pdf")]
    [InlineData("fake.csv", "text/csv", "zip")]
    [InlineData("fake.txt", "text/plain", "exe")]
    [InlineData("fake.txt", "text/plain", "nul")]
    [InlineData("fake.zip", "application/zip", "exe")]
    public void MagicBytes_ThatDoNotMatchTheExtension_AreRejected(string fileName, string contentType, string contentKind)
    {
        var content = contentKind switch
        {
            "png" => Png(),
            "jpg" => Jpeg(),
            "pdf" => Pdf(),
            "zip" => Zip(),
            "text" => Text(),
            "exe" => BinaryExe(),
            "nul" => NulText(),
            _ => throw new ArgumentOutOfRangeException(nameof(contentKind))
        };

        // The declared type can be perfectly consistent with the extension; the bytes are
        // what fail.
        Assert.Null(AttachmentPolicy.Validate(fileName, contentType, content.LongLength, TrackerAttachmentSettings.Default));
        Assert.False(AttachmentPolicy.MatchesSignature(fileName, content));
        Assert.False(AttachmentPolicy.MatchesSignature(fileName, contentType, content));
    }

    [Theory]
    [InlineData("evil.exe", "image/png")]
    [InlineData("evil.dll", "application/pdf")]
    [InlineData("evil.js", "text/plain")]
    [InlineData("evil.html", "text/plain")]
    [InlineData("evil.svg", "image/png")]
    [InlineData("noextension", "text/plain")]
    public void BlockedOrUnknownExtensions_AreRejected(string fileName, string contentType)
    {
        var error = AttachmentPolicy.Validate(fileName, contentType, 10, TrackerAttachmentSettings.Default);

        Assert.NotNull(error);
        Assert.False(AttachmentPolicy.MatchesSignature(fileName, contentType, Text()));
    }

    [Fact]
    public void DeclaredContentType_MustMatchTheExtension()
    {
        var error = AttachmentPolicy.Validate("shot.png", "image/jpeg", Png().LongLength, TrackerAttachmentSettings.Default);

        Assert.NotNull(error);
        Assert.Contains("image/jpeg", error);
        Assert.False(AttachmentPolicy.MatchesSignature("shot.png", "image/jpeg", Png()));
    }

    [Fact]
    public void EmptyAndOversizedFiles_AreRejected()
    {
        var settings = TrackerAttachmentSettings.Default;

        Assert.Equal("The file is empty.", AttachmentPolicy.Validate("empty.txt", "text/plain", 0, settings));
        Assert.Null(AttachmentPolicy.Validate("max.txt", "text/plain", 5L * 1024 * 1024, settings));

        var tooLarge = AttachmentPolicy.Validate("big.txt", "text/plain", 5L * 1024 * 1024 + 1, settings);

        Assert.NotNull(tooLarge);
        Assert.Contains("5 MB", tooLarge);
    }

    [Fact]
    public void DefaultLimits_RemainFiveFilesAndFiveMegabytes()
    {
        Assert.Equal(5, TrackerAttachmentSettings.Default.MaxFilesPerUpdate);
        Assert.Equal(5L * 1024 * 1024, TrackerAttachmentSettings.Default.MaxFileSizeBytes);
    }

    [Fact]
    public void AddUpdateValidator_AllowsFiveFilesAndRejectsSix()
    {
        var validator = new AddTrackerUpdateCommandValidator(TrackerAttachmentSettings.Default);

        AddTrackerUpdateCommand Command(int count) => new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Raj Patel",
            DeploymentUpdateAuthorRole.DevOps,
            Component: null,
            DeploymentUpdateStatus.InProgress,
            "Files",
            DetailsHtml: null,
            Notes: null,
            Enumerable.Range(0, count)
                .Select(index => new TrackerAttachmentInput($"file-{index}.txt", "text/plain", Text(), null))
                .ToList());

        Assert.True(validator.Validate(Command(5)).IsValid);

        var result = validator.Validate(Command(6));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("at most 5"));
    }

    [Fact]
    public void AddUpdateValidator_RejectsAFileWhoseMagicBytesLieAboutItsType()
    {
        var validator = new AddTrackerUpdateCommandValidator(TrackerAttachmentSettings.Default);

        var command = new AddTrackerUpdateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Raj Patel",
            DeploymentUpdateAuthorRole.DevOps,
            Component: null,
            DeploymentUpdateStatus.InProgress,
            "Sneaky",
            DetailsHtml: null,
            Notes: null,
            [new TrackerAttachmentInput("fake.png", "image/png", Pdf(), null)]);

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("does not match its extension or content type"));
    }

    [Fact]
    public void UploadValidator_RejectsAFileWhoseMagicBytesDoNotMatchTheHeader()
    {
        var validator = new UploadTrackerAttachmentCommandValidator(TrackerAttachmentSettings.Default);

        var valid = new UploadTrackerAttachmentCommand(
            UpdateId: null,
            UploadedBy: Guid.NewGuid(),
            FileName: "shot.png",
            ContentType: "image/png",
            Content: Png(),
            Description: null);

        var invalid = valid with { FileName = "fake.png", ContentType = "image/png", Content = Pdf() };

        Assert.True(validator.Validate(valid).IsValid);
        Assert.False(validator.Validate(invalid).IsValid);
    }
}
