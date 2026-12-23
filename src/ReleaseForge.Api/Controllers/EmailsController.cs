using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ReleaseForge.Application.Emails.Queries.GetEmails;

namespace ReleaseForge.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/emails")]
public class EmailsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Email history. Rows are written by server-side builders only: the previous POST
    /// endpoint accepted client-supplied HTML, subject and recipients, so it was removed.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] Guid? productId, CancellationToken cancellationToken)
    {
        var emails = await sender.Send(new GetEmailsQuery(productId), cancellationToken);
        return Ok(emails);
    }
}
