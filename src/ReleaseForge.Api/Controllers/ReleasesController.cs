using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReleaseForge.Application.Deployments.Queries.GetReleaseDeployments;
using ReleaseForge.Application.Releases.Commands.CancelRelease;
using ReleaseForge.Application.Releases.Commands.CreateRelease;
using ReleaseForge.Application.Releases.Commands.DeleteRelease;
using ReleaseForge.Application.Releases.Commands.DeployRelease;
using ReleaseForge.Application.Releases.Commands.PlanRelease;
using ReleaseForge.Application.Releases.Commands.RollbackRelease;
using ReleaseForge.Application.Releases.Commands.StartRelease;
using ReleaseForge.Application.Releases.Commands.UpdateRelease;
using ReleaseForge.Application.Releases.Queries.GetProductReleases;
using ReleaseForge.Application.Releases.Queries.GetReleaseById;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/products/{productId:guid}/releases")]
public class ReleasesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(Guid productId, CancellationToken cancellationToken)
    {
        var releases = await sender.Send(new GetProductReleasesQuery(productId), cancellationToken);
        return Ok(releases);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var release = await sender.Send(new GetReleaseByIdQuery(productId, id), cancellationToken);

        return release is null ? NotFound() : Ok(release);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Create(Guid productId, CreateReleaseCommand command, CancellationToken cancellationToken)
    {
        if (productId != command.ProductId)
            return BadRequest("ProductId mismatch");

        var release = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { productId, id = release.Id }, release);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Update(Guid productId, Guid id, UpdateReleaseCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest("Id mismatch");

        if (productId != command.ProductId)
            return BadRequest("ProductId mismatch");

        var release = await sender.Send(command, cancellationToken);
        return Ok(release);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Delete(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteReleaseCommand(productId, id), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/plan")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Plan(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var release = await sender.Send(new PlanReleaseCommand(productId, id), cancellationToken);
        return Ok(release);
    }

    [HttpPost("{id:guid}/start")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Start(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var release = await sender.Send(new StartReleaseCommand(productId, id), cancellationToken);
        return Ok(release);
    }

    [HttpPost("{id:guid}/deploy")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Deploy(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var release = await sender.Send(new DeployReleaseCommand(productId, id), cancellationToken);
        return Ok(release);
    }

    [HttpPost("{id:guid}/rollback")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Rollback(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var release = await sender.Send(new RollbackReleaseCommand(productId, id), cancellationToken);
        return Ok(release);
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Cancel(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var release = await sender.Send(new CancelReleaseCommand(productId, id), cancellationToken);
        return Ok(release);
    }

    [HttpGet("{id:guid}/deployments")]
    public async Task<IActionResult> GetDeployments(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var release = await sender.Send(new GetReleaseByIdQuery(productId, id), cancellationToken);
        if (release is null)
            return NotFound();

        var deployments = await sender.Send(new GetReleaseDeploymentsQuery(id), cancellationToken);
        return Ok(deployments);
    }
}
