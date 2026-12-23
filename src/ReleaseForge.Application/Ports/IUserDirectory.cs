namespace ReleaseForge.Application.Ports;

/// <summary>Basic user list for read-only features such as the assistant.</summary>
public sealed record DirectoryUser(Guid Id, string Name, string Email, string Role);

public interface IUserDirectory
{
    Task<IReadOnlyList<DirectoryUser>> GetAllAsync(CancellationToken cancellationToken = default);
}
