using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Controllers;

public sealed record UserDto(string Id, string Name, string Email, string Title);

[ApiController]
[Authorize]
[Route("api/users")]
public class UsersController(UserManager<ApplicationUser> userManager) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var users = await userManager.Users
            .OrderBy(user => user.DisplayName)
            .ToListAsync(cancellationToken);

        var result = new List<UserDto>();
        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);
            result.Add(new UserDto(
                user.Id,
                user.DisplayName ?? user.UserName ?? user.Email ?? user.Id,
                user.Email ?? string.Empty,
                roles.FirstOrDefault() ?? "Member"));
        }

        return Ok(result);
    }
}
