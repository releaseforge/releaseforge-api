using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Auth;

/// <summary>Creates the JWT and the response body shared by password and passkey sign-in.</summary>
public sealed class TokenService(
    UserManager<ApplicationUser> userManager,
    IOptions<JwtSettings> jwtSettings)
{
    public async Task<AuthResponse> CreateAuthResponseAsync(ApplicationUser user)
    {
        var roles = (await userManager.GetRolesAsync(user)).ToArray();
        return new AuthResponse(GenerateToken(user, roles), user.Id, user.Email!, user.DisplayName, roles);
    }

    private string GenerateToken(ApplicationUser user, IReadOnlyList<string> roles)
    {
        var settings = jwtSettings.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Email, user.Email!),
            new(ClaimTypes.Name, user.DisplayName ?? user.Email!)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(settings.ExpirationInMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
