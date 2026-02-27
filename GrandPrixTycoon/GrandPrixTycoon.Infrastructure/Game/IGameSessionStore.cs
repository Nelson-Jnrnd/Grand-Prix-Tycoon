namespace GrandPrixTycoon.Infrastructure.Game;

/// <summary>
/// Low-level file storage for game sessions.
/// </summary>
public interface IGameSessionStore
{
    Task EnsureInitializedAsync(CancellationToken ct = default);
    Task<Stream> OpenReadAsync(CancellationToken ct = default);
    Task<Stream> OpenWriteAsync(CancellationToken ct = default);
}
