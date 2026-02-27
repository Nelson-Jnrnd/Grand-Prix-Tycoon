using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Service for game session business logic and orchestration.
/// </summary>
public interface IGameSessionService
{
    /// <summary>
    /// Gets a game session by its ID.
    /// </summary>
    Task<GameSession?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Gets all saved games ordered by last played date.
    /// </summary>
    Task<IReadOnlyList<GameSessionSummary>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Creates a new game session with the specified parameters.
    /// </summary>
    Task<GameSession> CreateAsync(CreateGameRequest request, CancellationToken ct = default);

    /// <summary>
    /// Updates an existing game session.
    /// </summary>
    Task UpdateAsync(GameSession session, CancellationToken ct = default);

    /// <summary>
    /// Deletes a game session by its ID.
    /// </summary>
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Gets all available series for starting a new game.
    /// </summary>
    Task<IReadOnlyList<SeriesSelectionItem>> GetAvailableSeriesAsync(CancellationToken ct = default);

    /// <summary>
    /// Gets teams available in a series for the most recent season.
    /// </summary>
    Task<IReadOnlyList<TeamSelectionItem>> GetTeamsForSeriesAsync(int seriesId, CancellationToken ct = default);
}
