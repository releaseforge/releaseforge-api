namespace ReleaseForge.Application.Common.Exceptions;

/// <summary>
/// The caller edited a row that changed since it was read. The API maps this to 409 like
/// EF Core's own <c>DbUpdateConcurrencyException</c>.
/// </summary>
public sealed class ConcurrencyConflictException()
    : Exception("The record was changed by someone else. Reload and try again.");
