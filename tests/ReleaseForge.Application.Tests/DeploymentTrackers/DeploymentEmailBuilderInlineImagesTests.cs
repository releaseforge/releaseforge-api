using ReleaseForge.Application.DeploymentTrackers.Emails;
using ReleaseForge.Domain.Entities;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Security;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class DeploymentEmailBuilderInlineImagesTests
{
    private static readonly byte[] PngBytes =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x01, 0x02];

    private static DeploymentTracker TrackerWithDetails(string detailsHtml)
    {
        var tracker = new DeploymentTracker(
            "Checkout release",
            description: null,
            "Production",
            DateTime.UtcNow.AddMinutes(5),
            Guid.NewGuid(),
            [("lead@example.com", DeploymentRecipientType.To)]);

        tracker.Start();
        tracker.AddUpdate(
            1,
            DateTime.UtcNow,
            "Raj Patel",
            Guid.NewGuid(),
            DeploymentUpdateAuthorRole.DevOps,
            component: null,
            DeploymentUpdateStatus.InProgress,
            "Screenshot attached",
            detailsHtml,
            notes: null);

        return tracker;
    }

    private static DeploymentEmailBuilder RealBuilder() =>
        new(DeploymentEmailSettings.Default, new HtmlSanitizerService());

    [Fact]
    public void ADataImage_IsConvertedToACidReference_AndAnInlineResource()
    {
        var dataUri = $"data:image/png;base64,{Convert.ToBase64String(PngBytes)}";
        var tracker = TrackerWithDetails($"<p>See below</p><img src=\"{dataUri}\" alt=\"capture\">");

        var content = RealBuilder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 1);

        var image = Assert.Single(content.InlineImages!);
        Assert.Equal("image/png", image.ContentType);
        Assert.Equal("inline-1.png", image.FileName);
        Assert.Equal(PngBytes, image.Content);
        Assert.Matches(@"^[0-9a-f]{32}@releaseforge\.local$", image.ContentId);

        Assert.Contains($"<img src=\"cid:{image.ContentId}\"", content.HtmlBody);
        Assert.DoesNotContain("data:image", content.HtmlBody);
        Assert.DoesNotContain("View image", content.HtmlBody);
    }

    [Fact]
    public void MultipleDataImages_EachBecomeTheirOwnInlineResource()
    {
        var png = $"data:image/png;base64,{Convert.ToBase64String(PngBytes)}";
        var jpeg = $"data:image/jpeg;base64,{Convert.ToBase64String([0xFF, 0xD8, 0xFF, 0x00])}";
        var tracker = TrackerWithDetails(
            $"<p>One</p><img src=\"{png}\"><img src=\"{jpeg}\">");

        var content = RealBuilder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 1);

        Assert.NotNull(content.InlineImages);
        Assert.Equal(2, content.InlineImages!.Count);
        Assert.Equal("image/png", content.InlineImages[0].ContentType);
        Assert.Equal("image/jpeg", content.InlineImages[1].ContentType);
        Assert.Equal(2, content.InlineImages.Select(image => image.ContentId).Distinct().Count());
        Assert.Contains($"cid:{content.InlineImages[0].ContentId}", content.HtmlBody);
        Assert.Contains($"cid:{content.InlineImages[1].ContentId}", content.HtmlBody);
    }

    [Fact]
    public void TheOutboxRow_RoundTripsTheInlineImages()
    {
        var dataUri = $"data:image/png;base64,{Convert.ToBase64String(PngBytes)}";
        var tracker = TrackerWithDetails($"<p>See below</p><img src=\"{dataUri}\">");

        var message = RealBuilder().QueueThreadMail(tracker, EmailOutboxKind.Update, updateSeq: 1);
        var images = message.GetInlineImages();

        var image = Assert.Single(images);
        Assert.Equal("image/png", image.ContentType);
        Assert.Equal(PngBytes, image.Content);
        Assert.Contains($"cid:{image.ContentId}", message.HtmlBody);
    }

    [Fact]
    public void InlineImageCount_IsCappedPerMail_AndOverflowBecomesAPlaceholder()
    {
        var dataUri = $"data:image/png;base64,{Convert.ToBase64String(PngBytes)}";
        var images = string.Concat(Enumerable.Repeat($"<img src=\"{dataUri}\">", DeploymentEmailBuilder.MaxInlineImagesPerMail + 1));
        var tracker = TrackerWithDetails($"<p>Many</p>{images}");

        var content = RealBuilder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 1);

        Assert.NotNull(content.InlineImages);
        Assert.Equal(DeploymentEmailBuilder.MaxInlineImagesPerMail, content.InlineImages!.Count);
        Assert.Equal(
            DeploymentEmailBuilder.MaxInlineImagesPerMail,
            System.Text.RegularExpressions.Regex.Matches(content.HtmlBody, "cid:").Count);
        Assert.Contains("[image]", content.HtmlBody);
    }

    [Fact]
    public void InlineImageTotalBytes_IsCappedPerMail()
    {
        var imageBytes = new byte[14_000];
        PngBytes.CopyTo(imageBytes, 0);
        var dataUri = $"data:image/png;base64,{Convert.ToBase64String(imageBytes)}";

        var tracker = new DeploymentTracker(
            "Checkout release",
            description: null,
            "Production",
            DateTime.UtcNow.AddMinutes(5),
            Guid.NewGuid(),
            [("lead@example.com", DeploymentRecipientType.To)]);
        tracker.Start();

        for (var seq = 1; seq <= 10; seq++)
        {
            tracker.AddUpdate(
                seq,
                DateTime.UtcNow,
                "Raj Patel",
                Guid.NewGuid(),
                DeploymentUpdateAuthorRole.DevOps,
                component: null,
                DeploymentUpdateStatus.InProgress,
                $"Update {seq}",
                $"<p>Shot {seq}</p><img src=\"{dataUri}\">",
                notes: null);
        }

        var content = RealBuilder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 10);

        Assert.NotNull(content.InlineImages);
        var totalBytes = content.InlineImages!.Sum(image => image.Content.LongLength);
        Assert.True(totalBytes <= DeploymentEmailBuilder.MaxInlineImageTotalBytesPerMail);
        Assert.True(content.InlineImages!.Count < 10);
        Assert.Contains("[image]", content.HtmlBody);
    }

    [Fact]
    public void NonDataImages_KeepTheExistingViewImageLink()
    {
        var attachmentId = Guid.NewGuid();
        var tracker = TrackerWithDetails(
            $"<p>See below</p><img src=\"/api/deployment-tracker/attachments/{attachmentId}/content\">");

        var content = RealBuilder().BuildThread(tracker, EmailOutboxKind.Update, upToSeq: 1);

        Assert.NotNull(content.InlineImages);
        Assert.Empty(content.InlineImages!);
        Assert.Contains("View image", content.HtmlBody);
        Assert.DoesNotContain("<img", content.HtmlBody);
    }
}
