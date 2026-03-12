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
    Task<OfficialWeekendResult> SimulateAsync(Guid gameId, int round, CancellationToken ct = default);

    /// <summary>
    /// Applies the official weekend result, runs downstream side effects, and returns the authoritative completion envelope.
    /// </summary>
    Task<WeekendCompletionResult> FinalizeAsync(Guid gameId, OfficialWeekendResult result, CancellationToken ct = default);
}
