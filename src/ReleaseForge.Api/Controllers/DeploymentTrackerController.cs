using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentTrackers.Attachments;
using ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerRecipient;
using ReleaseForge.Application.DeploymentTrackers.Commands.AddTrackerUpdate;
using ReleaseForge.Application.DeploymentTrackers.Commands.CloseDeploymentTracker;
using ReleaseForge.Application.DeploymentTrackers.Commands.CreateDeploymentTracker;
using ReleaseForge.Application.DeploymentTrackers.Commands.DeleteTrackerAttachment;
using ReleaseForge.Application.DeploymentTrackers.Commands.EditTrackerUpdate;
using ReleaseForge.Application.DeploymentTrackers.Commands.RemoveTrackerRecipient;
using ReleaseForge.Application.DeploymentTrackers.Commands.RescheduleDeploymentTracker;
using ReleaseForge.Application.DeploymentTrackers.Commands.StartDeploymentTracker;
using ReleaseForge.Application.DeploymentTrackers.Commands.UploadTrackerAttachment;
using ReleaseForge.Application.DeploymentTrackers.Queries.GetDeploymentTracker;
using ReleaseForge.Application.DeploymentTrackers.Queries.GetDeploymentTrackerEmailPreview;
using ReleaseForge.Application.DeploymentTrackers.Queries.GetTrackerAttachmentContent;
using ReleaseForge.Application.DeploymentTrackers.Queries.ListDeploymentTrackers;
using ReleaseForge.Domain.Enums;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Controllers;

public sealed record CreateDeploymentTrackerRequest(
    string Name,
    string? Description,
    string Environment,
    DateTime ScheduledAtUtc,
    List<DeploymentRecipientInput>? Recipients);

public sealed record CloseDeploymentTrackerRequest(DeploymentTrackerStatus Status);

public sealed record RescheduleDeploymentTrackerRequest(DateTime ScheduledAtUtc, uint RowVersion);


public sealed record EditTrackerUpdateRequest(string Summary, string? DetailsHtml, string? Notes, uint RowVersion);

public sealed record AddTrackerRecipientRequest(string Email, DeploymentRecipientType Type);

public sealed class AddTrackerUpdateRequest
{
    public DeploymentUpdateAuthorRole UpdatedByRole { get; set; } = DeploymentUpdateAuthorRole.DevOps;
    public DeploymentUpdateStatus Status { get; set; } = DeploymentUpdateStatus.InProgress;
    public string? Component { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string? DetailsHtml { get; set; }
    public string? Notes { get; set; }
    public List<IFormFile> Files { get; set; } = [];

    /// <summary>Optional per-file description, matched to <see cref="Files"/> by index.</summary>
    public List<string> FileDescriptions { get; set; } = [];
}

public sealed class UploadTrackerAttachmentRequest
{
    public IFormFile? File { get; set; }
    public Guid? UpdateId { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// Deployment tracker: one record per deployment, updated by DevOps, QA and Dev.
/// Creating, starting and closing is limited to Admin and DevOps.
/// </summary>
[ApiController]
[Authorize]
[Route("api/deployment-tracker")]
public class DeploymentTrackerController(
    ISender sender,
    TrackerAttachmentSettings attachmentSettings) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = AppRoles.TrackerManagers)]
    public async Task<IActionResult> Create(
        CreateDeploymentTrackerRequest request,
        CancellationToken cancellationToken)
    {
        var (userId, _) = CurrentUser();

        var command = new CreateDeploymentTrackerCommand(
            request.Name,
            request.Description,
            request.Environment,
            request.ScheduledAtUtc,
            userId,
            request.Recipients ?? []);

        var tracker = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = tracker.Id }, tracker);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] DeploymentTrackerStatus? status,
        CancellationToken cancellationToken)
    {
        var trackers = await sender.Send(new ListDeploymentTrackersQuery(status), cancellationToken);
        return Ok(trackers);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var tracker = await sender.Send(new GetDeploymentTrackerQuery(id), cancellationToken);
        return tracker is null ? NotFound() : Ok(tracker);
    }

    /// <summary>Moves a scheduled deployment; the pending reminder follows the new time.</summary>
    [HttpPut("{id:guid}/schedule")]
    [Authorize(Roles = AppRoles.TrackerManagers)]
    public async Task<IActionResult> Reschedule(
        Guid id,
        RescheduleDeploymentTrackerRequest request,
        CancellationToken cancellationToken)
    {
        var tracker = await sender.Send(
            new RescheduleDeploymentTrackerCommand(id, request.ScheduledAtUtc, request.RowVersion),
            cancellationToken);

        return Ok(tracker);
    }

    [HttpPost("{id:guid}/start")]
    [Authorize(Roles = AppRoles.TrackerManagers)]
    public async Task<IActionResult> Start(Guid id, CancellationToken cancellationToken)
    {
        var (userId, displayName) = CurrentUser();

        var tracker = await sender.Send(
            new StartDeploymentTrackerCommand(id, userId, displayName),
            cancellationToken);

        return Ok(tracker);
    }

    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = AppRoles.TrackerManagers)]
    public async Task<IActionResult> Close(
        Guid id,
        CloseDeploymentTrackerRequest request,
        CancellationToken cancellationToken)
    {
        var tracker = await sender.Send(
            new CloseDeploymentTrackerCommand(id, request.Status),
            cancellationToken);

        return Ok(tracker);
    }

    [HttpPost("{id:guid}/updates")]
    [Authorize(Roles = AppRoles.TrackerContributors)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TrackerAttachmentSettings.MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = TrackerAttachmentSettings.MaxUploadRequestBytes)]
    public async Task<IActionResult> AddUpdate(
        Guid id,
        [FromForm] AddTrackerUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var (userId, displayName) = CurrentUser();

        var files = new List<TrackerAttachmentInput>(request.Files.Count);

        for (var index = 0; index < request.Files.Count; index++)
        {
            var description = index < request.FileDescriptions.Count
                ? request.FileDescriptions[index]
                : null;

            files.Add(await ReadAttachmentAsync(request.Files[index], description, cancellationToken));
        }

        var command = new AddTrackerUpdateCommand(
            id,
            userId,
            displayName,
            request.UpdatedByRole,
            request.Component,
            request.Status,
            request.Summary,
            request.DetailsHtml,
            request.Notes,
            files);

        var tracker = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = tracker.Id }, tracker);
    }

    [HttpPut("updates/{updateId:guid}")]
    [Authorize(Roles = AppRoles.TrackerContributors)]
    public async Task<IActionResult> EditUpdate(
        Guid updateId,
        EditTrackerUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var (userId, _) = CurrentUser();

        // Author-only edits, with DevOps and Admin as the override.
        var canEditAny = User.IsInRole(AppRoles.DevOps) || User.IsInRole(AppRoles.Admin);

        var update = await sender.Send(
            new EditTrackerUpdateCommand(
                updateId,
                userId,
                canEditAny,
                request.Summary,
                request.DetailsHtml,
                request.Notes,
                request.RowVersion),
            cancellationToken);

        return Ok(update);
    }

    /// <summary>Stores one file. Inline editor images are uploaded here before the update is saved.</summary>
    [HttpPost("attachments")]
    [Authorize(Roles = AppRoles.TrackerContributors)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TrackerAttachmentSettings.MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = TrackerAttachmentSettings.MaxUploadRequestBytes)]
    public async Task<IActionResult> UploadAttachment(
        [FromForm] UploadTrackerAttachmentRequest request,
        CancellationToken cancellationToken)
    {
        var (userId, _) = CurrentUser();
        var file = request.File
            ?? throw new ValidationException("File", "A file is required.");

        var input = await ReadAttachmentAsync(file, request.Description, cancellationToken);

        var attachment = await sender.Send(
            new UploadTrackerAttachmentCommand(
                request.UpdateId,
                userId,
                input.FileName,
                input.ContentType,
                input.Content,
                input.Description),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, attachment);
    }

    /// <summary>Streams the file as an attachment with a type detected from its bytes.</summary>
    [HttpGet("attachments/{attachmentId:guid}/content")]
    public async Task<IActionResult> DownloadAttachment(
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        var content = await sender.Send(
            new GetTrackerAttachmentContentQuery(attachmentId),
            cancellationToken);

        if (content is null)
            return NotFound();

        var contentType = AttachmentDownload.ResolveContentType(content);
        var fileName = AttachmentDownload.SanitizeFileName(content.FileName);
        var disposition = new ContentDispositionHeaderValue("attachment");

        disposition.SetHttpFileName(fileName);

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Disposition"] = disposition.ToString();

        return File(content.Content, contentType);
    }

    [HttpDelete("attachments/{attachmentId:guid}")]
    [Authorize(Roles = AppRoles.TrackerContributors)]
    public async Task<IActionResult> DeleteAttachment(Guid attachmentId, CancellationToken cancellationToken)
    {
        var (userId, _) = CurrentUser();
        await sender.Send(new DeleteTrackerAttachmentCommand(attachmentId, userId), cancellationToken);

        return NoContent();
    }

    /// <summary>Adds a To or Cc recipient. Duplicate addresses are ignored.</summary>
    [HttpPost("{id:guid}/recipients")]
    [Authorize(Roles = AppRoles.TrackerManagers)]
    public async Task<IActionResult> AddRecipient(
        Guid id,
        AddTrackerRecipientRequest request,
        CancellationToken cancellationToken)
    {
        var recipient = await sender.Send(
            new AddTrackerRecipientCommand(id, request.Email, request.Type),
            cancellationToken);

        return StatusCode(StatusCodes.Status201Created, recipient);
    }

    [HttpDelete("{id:guid}/recipients/{recipientId:guid}")]
    [Authorize(Roles = AppRoles.TrackerManagers)]
    public async Task<IActionResult> RemoveRecipient(
        Guid id,
        Guid recipientId,
        CancellationToken cancellationToken)
    {
        await sender.Send(new RemoveTrackerRecipientCommand(id, recipientId), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Renders the mail that would be sent for an update (or the next mail when seq is
    /// omitted), using the same builder the outbox worker uses.
    /// </summary>
    [HttpGet("{id:guid}/email-preview")]
    public async Task<IActionResult> EmailPreview(
        Guid id,
        [FromQuery] int? seq,
        CancellationToken cancellationToken)
    {
        var preview = await sender.Send(
            new GetDeploymentTrackerEmailPreviewQuery(id, seq),
            cancellationToken);

        return preview is null ? NotFound() : Ok(preview);
    }

    private async Task<TrackerAttachmentInput> ReadAttachmentAsync(
        IFormFile file,
        string? description,
        CancellationToken cancellationToken)
    {
        if (file.Length <= 0)
            throw new ValidationException("Files", $"{file.FileName} is empty.");

        if (file.Length > attachmentSettings.MaxFileSizeBytes)
        {
            var limitInMegabytes = attachmentSettings.MaxFileSizeBytes / (1024 * 1024);
            throw new ValidationException("Files", $"{file.FileName} exceeds the {limitInMegabytes} MB limit.");
        }

        using var buffer = new MemoryStream((int)file.Length);

        await using (var stream = file.OpenReadStream())
            await stream.CopyToAsync(buffer, cancellationToken);

        return new TrackerAttachmentInput(
            file.FileName,
            string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            buffer.ToArray(),
            string.IsNullOrWhiteSpace(description) ? null : description);
    }

    private (Guid Id, string DisplayName) CurrentUser()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(id, out var userId))
            throw new ValidationException("User", "The signed-in user could not be resolved.");

        var displayName = User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue(ClaimTypes.Email)
            ?? userId.ToString();

        return (userId, displayName);
    }
}
