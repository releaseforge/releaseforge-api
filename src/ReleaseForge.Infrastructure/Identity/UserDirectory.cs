using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ReleaseForge.Application.Ports;

namespace ReleaseForge.Infrastructure.Identity;

internal sealed class UserDirectory(UserManager<ApplicationUser> userManager) : IUserDirectory
{
    public async Task<IReadOnlyList<DirectoryUser>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        // Only active accounts resolve to recipients: deleted users are gone from Identity and
        // locked-out accounts are excluded until their lockout expires.
        var users = await userManager.Users
            .Where(user =>
                !user.LockoutEnabled ||
                user.LockoutEnd == null ||
                user.LockoutEnd <= now)
            .OrderBy(user => user.DisplayName)
            .ToListAsync(cancellationToken);

        var result = new List<DirectoryUser>(users.Count);

        foreach (var user in users)
        {
            var roles = await userManager.GetRolesAsync(user);

            result.Add(new DirectoryUser(
                Guid.TryParse(user.Id, out var userId) ? userId : Guid.Empty,
                user.DisplayName ?? user.UserName ?? user.Email ?? user.Id,
                user.Email ?? string.Empty,
                string.Join(", ", roles)));
        }

        return result;
    }
}
