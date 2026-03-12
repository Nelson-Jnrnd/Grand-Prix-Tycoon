namespace GrandPrixTycoon.Application.Championship;

/// <summary>
/// Service for reading and updating the active championship season state.
/// </summary>
public interface IChampionshipService
{
    /// <summary>
    /// Gets a snapshot of the current championship standings and progress.
    /// </summary>
    Task<ChampionshipSnapshot> GetSnapshotAsync(Guid gameId, CancellationToken ct = default);

    /// <summary>
    /// Applies an official scored round result to the championship state.
    /// Throws if the round is invalid, already applied, or uses an unsupported amendment flow.
     /// </summary>
    Task<ChampionshipApplyResult> ApplyOfficialRoundResultAsync(Guid gameId, OfficialRoundResult payload, CancellationToken ct = default);

    /// <summary>
    /// Finalizes the active season once all rounds have official results.
    /// </summary>
    Task FinalizeSeasonAsync(Guid gameId, CancellationToken ct = default);

    /// <summary>
    /// Gets a season-end facing summary derived from the authoritative championship state.
    /// </summary>
    Task<ChampionshipSeasonSummary> GetSeasonSummaryAsync(Guid gameId, CancellationToken ct = default);
}
