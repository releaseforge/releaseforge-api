using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using ReleaseForge.Infrastructure.Identity;

namespace ReleaseForge.Api.Auth;

/// <summary>
/// WebAuthn/FIDO2 passkeys. A passkey replaces the password: the browser signs a
/// server challenge with a private key that never leaves the device.
/// </summary>
[ApiController]
[Route("api/auth/passkeys")]
public class PasskeysController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    TokenService tokenService) : ControllerBase
{
    /// <summary>Options for a new passkey on the signed-in account.</summary>
    [Authorize]
    [HttpPost("options")]
    public async Task<IActionResult> CreationOptions()
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
            return Unauthorized();

        var optionsJson = await signInManager.MakePasskeyCreationOptionsAsync(new PasskeyUserEntity
        {
            Id = user.Id,
            Name = user.UserName ?? user.Email!,
            DisplayName = user.DisplayName ?? user.UserName ?? user.Email!
        });

        return RawJson(optionsJson);
    }

    /// <summary>Verifies the credential from the browser and stores the passkey.</summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Register(PasskeyCredentialRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
            return Unauthorized();

        PasskeyAttestationResult result;
        try
        {
            result = await signInManager.PerformPasskeyAttestationAsync(request.CredentialJson);
        }
        catch (InvalidOperationException)
        {
            // No options were requested first, or the options cookie expired.
            return BadRequest(new { Message = "Request new passkey options and try again." });
        }

        if (!result.Succeeded)
            return BadRequest(new { Message = result.Failure?.Message ?? "The passkey could not be verified." });

        // The creation state is unsigned, so check that it belongs to this account.
        if (!string.Equals(result.UserEntity.Id, user.Id, StringComparison.Ordinal))
            return BadRequest(new { Message = "The passkey does not belong to the signed-in user." });

        var stored = await userManager.AddOrUpdatePasskeyAsync(user, result.Passkey);
        if (!stored.Succeeded)
            return BadRequest(new { Errors = stored.Errors.Select(e => e.Description) });

        return NoContent();
    }

    /// <summary>Options for signing in. Send no email for a usernameless (discoverable) sign-in.</summary>
    [AllowAnonymous]
    [HttpPost("login/options")]
    public async Task<IActionResult> LoginOptions([FromBody] PasskeyLoginOptionsRequest? request)
    {
        ApplicationUser? user = null;
        if (!string.IsNullOrWhiteSpace(request?.Email))
        {
            user = await userManager.FindByEmailAsync(request.Email);
            if (user is null)
                return NotFound(new { Message = "No account uses this email." });
        }

        var optionsJson = await signInManager.MakePasskeyRequestOptionsAsync(user);
        return RawJson(optionsJson);
    }

    /// <summary>Verifies the signed challenge and returns a JWT for the user.</summary>
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(PasskeyCredentialRequest request)
    {
        PasskeyAssertionResult<ApplicationUser> result;
        try
        {
            result = await signInManager.PerformPasskeyAssertionAsync(request.CredentialJson);
        }
        catch (InvalidOperationException)
        {
            // No options were requested first, or the options cookie expired.
            return BadRequest(new { Message = "Request new passkey options and try again." });
        }

        if (!result.Succeeded || result.User is null)
            return Unauthorized(new { Message = result.Failure?.Message ?? "Passkey sign-in failed." });

        // Stores the new signature counter, so a replayed assertion stops working.
        await userManager.AddOrUpdatePasskeyAsync(result.User, result.Passkey);

        return Ok(await tokenService.CreateAuthResponseAsync(result.User));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> List()
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
            return Unauthorized();

        var passkeys = await userManager.GetPasskeysAsync(user);
        return Ok(passkeys.Select(p => new PasskeySummary(
            WebEncoders.Base64UrlEncode(p.CredentialId),
            p.Name,
            p.CreatedAt)));
    }

    [Authorize]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
            return Unauthorized();

        byte[] credentialId;
        try
        {
            credentialId = WebEncoders.Base64UrlDecode(id);
        }
        catch (FormatException)
        {
            return BadRequest(new { Message = "Invalid passkey id." });
        }

        var stored = await userManager.RemovePasskeyAsync(user, credentialId);
        if (!stored.Succeeded)
            return NotFound(new { Message = "The passkey was not found." });

        return NoContent();
    }

    private async Task<ApplicationUser?> GetCurrentUserAsync()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return userId is null ? null : await userManager.FindByIdAsync(userId);
    }

    private ContentResult RawJson(string json) => Content(json, "application/json");
}
