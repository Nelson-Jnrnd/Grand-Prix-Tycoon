using GrandPrixTycoon.Domain.Championship;

namespace GrandPrixTycoon.Application.Championship;

/// <summary>
/// Persistence interface for championship season state (per-game).
/// </summary>
public interface IChampionshipRepository
{
    Task<IReadOnlyList<CompletedRace>> GetCompletedRacesAsync(Guid gameId, CancellationToken ct = default);

    Task<IReadOnlyList<DriverRaceResult>> GetAllResultsAsync(Guid gameId, CancellationToken ct = default);

    Task<bool> IsRoundCompletedAsync(Guid gameId, int round, CancellationToken ct = default);

    Task AddRaceResultAsync(Guid gameId, CompletedRace race, IReadOnlyList<DriverRaceResult> results, CancellationToken ct = default);
}
