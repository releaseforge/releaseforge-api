using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReleaseForge.Application.Pipelines.Commands.CreatePipeline;
using ReleaseForge.Application.Pipelines.Commands.DeletePipeline;
using ReleaseForge.Application.Pipelines.Commands.UpdatePipeline;
using ReleaseForge.Application.Pipelines.Queries.GetServicePipelines;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/services/{serviceId:guid}/pipelines")]
public class PipelinesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(Guid serviceId, CancellationToken cancellationToken)
    {
        var pipelines = await sender.Send(new GetServicePipelinesQuery(serviceId), cancellationToken);
        return Ok(pipelines);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid serviceId, Guid id, CancellationToken cancellationToken)
    {
        var pipelines = await sender.Send(new GetServicePipelinesQuery(serviceId), cancellationToken);
        var pipeline = pipelines.FirstOrDefault(p => p.Id == id);

        return pipeline is null ? NotFound() : Ok(pipeline);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Create(Guid serviceId, CreatePipelineCommand command, CancellationToken cancellationToken)
    {
        if (serviceId != command.ServiceId)
            return BadRequest("ServiceId mismatch");

        var pipeline = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { serviceId, id = pipeline.Id }, pipeline);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Update(Guid serviceId, Guid id, UpdatePipelineCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest("Id mismatch");

        if (serviceId != command.ServiceId)
            return BadRequest("ServiceId mismatch");

        var pipeline = await sender.Send(command, cancellationToken);
        return Ok(pipeline);
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = AppRoles.Writers)]
    public async Task<IActionResult> Delete(Guid serviceId, Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeletePipelineCommand(serviceId, id), cancellationToken);
        return NoContent();
    }
}
