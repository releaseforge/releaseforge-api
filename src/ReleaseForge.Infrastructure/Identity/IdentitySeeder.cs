using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ReleaseForge.Infrastructure.Identity;

/// <summary>
/// Creates the application roles and, in development, the demo accounts. Safe to run on every start.
/// </summary>
public static class IdentitySeeder
{
    /// <summary>Password of the demo accounts. Local development only.</summary>
    public const string DemoPassword = "Releaseforge#2026";

    private static readonly (string Email, string DisplayName, string Role)[] DemoAccounts =
    [
        ("john.carter@releaseforge.io", "John Carter", AppRoles.Developer),
        ("sarah.wilson@releaseforge.io", "Sarah Wilson", AppRoles.ReleaseManager),
        ("michael.brown@releaseforge.io", "Michael Brown", AppRoles.Developer),
        ("emma.davis@releaseforge.io", "Emma Davis", AppRoles.Admin),
        ("alex.morgan@releaseforge.io", "Alex Morgan", AppRoles.ReleaseManager),
        ("priya.nair@releaseforge.io", "Priya Nair", AppRoles.ReleaseManager),
        ("raj.patel@releaseforge.io", "Raj Patel", AppRoles.DevOps),
        ("lina.hoffmann@releaseforge.io", "Lina Hoffmann", AppRoles.QA)
    ];

    public static async Task SeedAsync(IServiceProvider services, bool seedDemoAccounts, CancellationToken cancellationToken = default)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IdentitySeeder));

        foreach (var role in AppRoles.All)
        {
            if (await roleManager.RoleExistsAsync(role))
                continue;

            var result = await roleManager.CreateAsync(new IdentityRole(role));
            if (!result.Succeeded)
                throw new InvalidOperationException(
                    $"Cannot create role '{role}': {string.Join("; ", result.Errors.Select(e => e.Description))}");

            logger.LogInformation("Created role {Role}.", role);
        }

        if (!seedDemoAccounts)
            return;

        foreach (var (email, displayName, role) in DemoAccounts)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    DisplayName = displayName
                };

                var created = await userManager.CreateAsync(user, DemoPassword);
                if (!created.Succeeded)
                    throw new InvalidOperationException(
                        $"Cannot create demo user '{email}': {string.Join("; ", created.Errors.Select(e => e.Description))}");

                logger.LogInformation("Created demo user {Email}.", email);
            }

            if (await userManager.IsInRoleAsync(user, role))
                continue;

            var added = await userManager.AddToRoleAsync(user, role);
            if (!added.Succeeded)
                throw new InvalidOperationException(
                    $"Cannot add role '{role}' to '{email}': {string.Join("; ", added.Errors.Select(e => e.Description))}");

            logger.LogInformation("Assigned role {Role} to {Email}.", role, email);
        }
    }
}
