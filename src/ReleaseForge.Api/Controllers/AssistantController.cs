using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReleaseForge.Application.Assistant;

namespace ReleaseForge.Api.Controllers;

public sealed record AskAssistantRequest(string Question, List<AssistantMessageDto>? History);

/// <summary>Chat with the local Ollama assistant about any ReleaseForge feature.</summary>
[ApiController]
[Authorize]
[Route("api/assistant")]
public class AssistantController(ISender sender) : ControllerBase
{
    [HttpPost("chat")]
    public async Task<IActionResult> Chat(
        AskAssistantRequest request,
        CancellationToken cancellationToken)
    {
        var answer = await sender.Send(
            new AskAssistantQuery(request.Question, request.History),
            cancellationToken);

        return Ok(answer);
    }
}
