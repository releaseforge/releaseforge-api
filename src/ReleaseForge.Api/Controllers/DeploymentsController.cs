using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReleaseForge.Application.Deployments.Commands.CancelDeployment;
using ReleaseForge.Application.Deployments.Commands.CreateDeployment;
using ReleaseForge.Application.Deployments.Commands.ExplainDeploymentFailure;
using ReleaseForge.Application.Deployments.Commands.FailDeployment;
using ReleaseForge.Application.Deployments.Commands.RollbackDeployment;
using ReleaseForge.Application.Deployments.Commands.StartDeployment;
using ReleaseForge.Application.Deployments.Commands.SucceedDeployment;
using ReleaseForge.Application.Deployments.Queries.GetDeploymentById;
using ReleaseForge.Application.Deployments.Queries.GetDeployments;
using ReleaseForge.Application.Deployments.Queries.GetDeploymentTriage;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/deployments")]
public class DeploymentsController(ISender sender) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = AppRoles.Operators)]
    public async Task<IActionResult> Create(CreateDeploymentCommand command, CancellationToken cancellationToken)
    {
        var deployment = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = deployment.Id }, deployment);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? productId,
        CancellationToken cancellationToken)
    {
        var deployments = await sender.Send(new GetDeploymentsQuery(productId), cancellationToken);
        return Ok(deployments);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var deployment = await sender.Send(new GetDeploymentByIdQuery(id), cancellationToken);

        return deployment is null ? NotFound() : Ok(deployment);
    }

    [HttpPost("{id:guid}/start")]
    [Authorize(Roles = AppRoles.Operators)]
    public async Task<IActionResult> Start(Guid id, CancellationToken cancellationToken)
    {
        var deployment = await sender.Send(new StartDeploymentCommand(id), cancellationToken);
        return Ok(deployment);
    }

    [HttpPost("{id:guid}/succeed")]
    [Authorize(Roles = AppRoles.Operators)]
    public async Task<IActionResult> Succeed(Guid id, CancellationToken cancellationToken)
    {
        var deployment = await sender.Send(new SucceedDeploymentCommand(id), cancellationToken);
        return Ok(deployment);
    }

    [HttpPost("{id:guid}/fail")]
    [Authorize(Roles = AppRoles.Operators)]
    public async Task<IActionResult> Fail(Guid id, CancellationToken cancellationToken)
    {
        var deployment = await sender.Send(new FailDeploymentCommand(id), cancellationToken);
        return Ok(deployment);
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = AppRoles.Operators)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var deployment = await sender.Send(new CancelDeploymentCommand(id), cancellationToken);
        return Ok(deployment);
    }

    [HttpPost("{id:guid}/rollback")]
    [Authorize(Roles = AppRoles.Operators)]
    public async Task<IActionResult> Rollback(Guid id, CancellationToken cancellationToken)
    {
        var deployment = await sender.Send(new RollbackDeploymentCommand(id), cancellationToken);
        return Ok(deployment);
    }

    /// <summary>Starts an AI failure triage. The worker completes it in the background.</summary>
    [HttpPost("{id:guid}/triage")]
    public async Task<IActionResult> ExplainFailure(Guid id, CancellationToken cancellationToken)
    {
        var triage = await sender.Send(new ExplainDeploymentFailureCommand(id), cancellationToken);
        return Accepted($"/api/deployments/{id}/triage", new { id = triage.Id });
    }

    [HttpGet("{id:guid}/triage")]
    public async Task<IActionResult> GetTriage(Guid id, CancellationToken cancellationToken)
    {
        var triage = await sender.Send(new GetDeploymentTriageQuery(id), cancellationToken);
        return triage is null ? NotFound() : Ok(triage);
    }
}
