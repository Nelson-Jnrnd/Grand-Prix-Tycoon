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
    /// Applies a completed race result to the championship state.
    /// Throws if the round has already been completed.
    /// </summary>
    Task ApplyRaceResultAsync(Guid gameId, RaceResultPayload payload, CancellationToken ct = default);
}
