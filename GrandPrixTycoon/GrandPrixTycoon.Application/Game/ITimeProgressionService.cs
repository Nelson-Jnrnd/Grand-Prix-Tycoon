namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Handles advancing game time through the season timeline.
/// </summary>
public interface ITimeProgressionService
{
    /// <summary>
    /// Advances the game to the next event, processes it, and persists the updated state.
    /// Returns null if no events remain in the season.
    /// </summary>
    Task<AdvanceResult?> AdvanceAsync(Guid gameId, CancellationToken ct = default);

    /// <summary>
    /// Gets the current season progress information for display.
    /// </summary>
    Task<SeasonProgressInfo> GetProgressAsync(Guid gameId, CancellationToken ct = default);
}
