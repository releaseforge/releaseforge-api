using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReleaseForge.Application.Environments.Commands.CreateEnvironment;
using ReleaseForge.Application.Environments.Commands.DeleteEnvironment;
using ReleaseForge.Application.Environments.Commands.UpdateEnvironment;
using ReleaseForge.Application.Environments.Queries.GetProductEnvironments;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/products/{productId:guid}/environments")]
public class EnvironmentsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(Guid productId, CancellationToken cancellationToken)
    {
        var environments = await sender.Send(new GetProductEnvironmentsQuery(productId), cancellationToken);
        return Ok(environments);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var environments = await sender.Send(new GetProductEnvironmentsQuery(productId), cancellationToken);
        var environment = environments.FirstOrDefault(e => e.Id == id);

        return environment is null ? NotFound() : Ok(environment);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Create(Guid productId, CreateEnvironmentCommand command, CancellationToken cancellationToken)
    {
        if (productId != command.ProductId)
            return BadRequest("ProductId mismatch");

        var environment = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { productId, id = environment.Id }, environment);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Update(Guid productId, Guid id, UpdateEnvironmentCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest("Id mismatch");

        if (productId != command.ProductId)
            return BadRequest("ProductId mismatch");

        var environment = await sender.Send(command, cancellationToken);
        return Ok(environment);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Delete(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteEnvironmentCommand(productId, id), cancellationToken);
        return NoContent();
    }
}
