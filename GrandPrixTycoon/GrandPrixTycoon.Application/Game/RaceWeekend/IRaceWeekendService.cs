using GrandPrixTycoon.Domain.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Orchestrates the race weekend pipeline: loading context, resolving results, and finalizing state.
/// </summary>
public interface IRaceWeekendService
{
    /// <summary>
    /// Loads the race weekend context for the given round.
    /// </summary>
    Task<RaceWeekendContext> GetContextAsync(Guid gameId, int round, CancellationToken ct = default);

    /// <summary>
    /// Resolves qualifying and race results for the given round.
    /// </summary>
    Task<RaceWeekendResult> SimulateAsync(Guid gameId, int round, CancellationToken ct = default);

    /// <summary>
    /// Applies results to the championship, advances the session date, and completes the round.
    /// </summary>
    Task FinalizeAsync(Guid gameId, RaceWeekendResult result, CancellationToken ct = default);
}
