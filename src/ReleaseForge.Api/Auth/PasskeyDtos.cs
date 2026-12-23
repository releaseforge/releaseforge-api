namespace ReleaseForge.Api.Auth;

/// <summary>Credential JSON from <c>PublicKeyCredential.toJSON()</c>.</summary>
public sealed record PasskeyCredentialRequest(string CredentialJson);

/// <summary>Optional email. Without it the server returns a discoverable (usernameless) request.</summary>
public sealed record PasskeyLoginOptionsRequest(string? Email);

/// <summary>Safe view of a stored passkey. Never returns the public key.</summary>
public sealed record PasskeySummary(string Id, string? Name, DateTimeOffset CreatedAt);
