using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReleaseForge.Application.Deployments.Queries.GetServiceDeployments;
using ReleaseForge.Application.Services.Commands.CreateService;
using ReleaseForge.Application.Services.Commands.DeleteService;
using ReleaseForge.Application.Services.Commands.UpdateService;
using ReleaseForge.Application.Services.Queries.GetProductServices;
using ReleaseForge.Application.Services.Queries.GetService;
using ReleaseForge.Application.Services.Queries.GetServiceById;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/products/{productId:guid}/services")]
public class ServicesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(Guid productId, CancellationToken cancellationToken)
    {
        var services = await sender.Send(new GetProductServicesQuery(productId), cancellationToken);
        return Ok(services);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var service = await sender.Send(new GetServiceByIdQuery(productId, id), cancellationToken);

        return service is null ? NotFound() : Ok(service);
    }

    [HttpGet("/api/services/{id:guid}")]
    public async Task<IActionResult> GetAnyById(Guid id, CancellationToken cancellationToken)
    {
        var service = await sender.Send(new GetServiceQuery(id), cancellationToken);
        return service is null ? NotFound() : Ok(service);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Create(Guid productId, CreateServiceCommand command, CancellationToken cancellationToken)
    {
        if (productId != command.ProductId)
            return BadRequest("ProductId mismatch");

        var service = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { productId, id = service.Id }, service);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Update(Guid productId, Guid id, UpdateServiceCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest("Id mismatch");

        if (productId != command.ProductId)
            return BadRequest("ProductId mismatch");

        var service = await sender.Send(command, cancellationToken);
        return Ok(service);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Delete(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeleteServiceCommand(productId, id), cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/deployments")]
    public async Task<IActionResult> GetDeployments(Guid productId, Guid id, CancellationToken cancellationToken)
    {
        var service = await sender.Send(new GetServiceByIdQuery(productId, id), cancellationToken);
        if (service is null)
            return NotFound();

        var deployments = await sender.Send(new GetServiceDeploymentsQuery(id), cancellationToken);
        return Ok(deployments);
    }
}
