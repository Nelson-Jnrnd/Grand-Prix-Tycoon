namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface IRaceWeekendCompletionRepository
{
    Task<RaceWeekendCompletionState?> GetAsync(Guid gameId, int round, CancellationToken ct = default);

    Task UpsertAsync(Guid gameId, RaceWeekendCompletionState state, CancellationToken ct = default);
}
