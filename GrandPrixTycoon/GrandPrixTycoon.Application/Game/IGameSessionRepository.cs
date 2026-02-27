using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Repository for persisting game sessions.
/// </summary>
public interface IGameSessionRepository
{
    /// <summary>
    /// Gets a game session by its ID.
    /// </summary>
    Task<GameSession?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Gets all game sessions, ordered by last played date (most recent first).
    /// </summary>
    Task<IReadOnlyList<GameSession>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Gets the most recently played active game session, if any.
    /// </summary>
    Task<GameSession?> GetMostRecentActiveAsync(CancellationToken ct = default);

    /// <summary>
    /// Adds a new game session.
    /// </summary>
    Task AddAsync(GameSession session, CancellationToken ct = default);

    /// <summary>
    /// Updates an existing game session.
    /// </summary>
    Task UpdateAsync(GameSession session, CancellationToken ct = default);

    /// <summary>
    /// Deletes a game session.
    /// </summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}
