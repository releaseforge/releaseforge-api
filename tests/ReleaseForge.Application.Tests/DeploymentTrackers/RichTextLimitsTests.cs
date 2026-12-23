using ReleaseForge.Application.DeploymentTrackers;
using ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerUpdate;
using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Application.DeploymentTrackers.Commands.EditTrackerUpdate;
using ReleaseForge.Domain.Enums;

namespace ReleaseForge.Application.Tests.DeploymentTrackers;

public class RichTextLimitsTests
{
    private static string DataImage(int decodedBytes) =>
        $"<p>See below</p><img src=\"data:image/png;base64,{Convert.ToBase64String(new byte[decodedBytes])}\" alt=\"shot\">";

    [Fact]
    public void ASmallInlineImage_IsAccepted()
    {
        var html = DataImage(1024);

        Assert.Null(TrackerContentLimits.GetRichTextError(html));
    }

    [Fact]
    public void AnOversizedInlineImage_TellsTheUserToUploadItAsAnAttachment()
    {
        var html = DataImage(TrackerContentLimits.MaxInlineImageBytes + 1);

        var error = TrackerContentLimits.GetRichTextError(html);

        Assert.Equal(TrackerContentLimits.InlineImageTooLargeMessage, error);
        Assert.Contains("attachment", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HtmlOverTheLengthLimit_IsRejected()
    {
        var html = $"<p>{new string('x', TrackerContentLimits.MaxDetailsHtmlLength)}</p>";

        var error = TrackerContentLimits.GetRichTextError(html);

        Assert.NotNull(error);
        Assert.Contains(TrackerContentLimits.MaxDetailsHtmlLength.ToString(), error);
    }

    [Fact]
    public void AddUpdateValidator_RejectsAnOversizedInlineImage()
    {
        var validator = new AddTrackerUpdateCommandValidator(TrackerAttachmentSettings.Default);
        var command = new AddTrackerUpdateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Raj Patel",
            DeploymentUpdateAuthorRole.DevOps,
            Component: null,
            DeploymentUpdateStatus.InProgress,
            "Too big",
            DataImage(TrackerContentLimits.MaxInlineImageBytes + 1),
            Notes: null,
            Attachments: []);

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            error => error.ErrorMessage == TrackerContentLimits.InlineImageTooLargeMessage);
    }

    [Fact]
    public void EditUpdateValidator_RejectsHtmlOverTheLengthLimit()
    {
        var validator = new EditTrackerUpdateCommandValidator();
        var command = new EditTrackerUpdateCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            EditorCanEditAny: true,
            "Too long",
            $"<p>{new string('x', TrackerContentLimits.MaxDetailsHtmlLength)}</p>",
            Notes: null,
            RowVersion: 1);

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            error => error.ErrorMessage.Contains(TrackerContentLimits.MaxDetailsHtmlLength.ToString()));
    }
}
