using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReleaseForge.Application.Common.Exceptions;
using ReleaseForge.Application.DeploymentRequests.Commands.CreateDeploymentRequest;
using ReleaseForge.Application.DeploymentRequests.Commands.DecideDeploymentRequest;
using ReleaseForge.Application.DeploymentRequests.Queries.GetDeploymentRequests;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/products/{productId:guid}/deployment-requests")]
public class DeploymentRequestsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(
        Guid productId,
        [FromQuery] Guid? releaseId,
        CancellationToken cancellationToken)
    {
        var requests = await sender.Send(
            new GetDeploymentRequestsQuery(productId, releaseId),
            cancellationToken);

        return Ok(requests);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Operators)]
    public async Task<IActionResult> Create(
        Guid productId,
        CreateDeploymentRequestCommand command,
        CancellationToken cancellationToken)
    {
        // The requester is the authenticated caller, never a value supplied by the client.
        var request = await sender.Send(
            command with { ProductId = productId, RequestedById = CurrentUserId() },
            cancellationToken);

        return Ok(request);
    }

    private Guid CurrentUserId()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(id, out var userId))
            throw new ValidationException("User", "The signed-in user could not be resolved.");

        return userId;
    }
}

[ApiController]
[Authorize]
[Route("api/deployment-requests")]
public class DeploymentDecisionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? productId,
        CancellationToken cancellationToken)
    {
        var requests = await sender.Send(new GetAllDeploymentRequestsQuery(productId), cancellationToken);
        return Ok(requests);
    }

    [HttpPost("{id:guid}/decision")]
    [Authorize(Roles = AppRoles.Operators)]
    public async Task<IActionResult> Decide(
        Guid id,
        DecideDeploymentRequestCommand command,
        CancellationToken cancellationToken)
    {
        // Decisions are recorded against the authenticated caller; the entity rejects
        // anyone who is not a listed approver, and rejects self-approval.
        var request = await sender.Send(
            command with
            {
                Id = id,
                DecidedById = CurrentUserId(),
                IsAdmin = User.IsInRole(AppRoles.Admin)
            },
            cancellationToken);

        return Ok(request);
    }

    private Guid CurrentUserId()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(id, out var userId))
            throw new ValidationException("User", "The signed-in user could not be resolved.");

        return userId;
    }
}
