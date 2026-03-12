namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public interface IRaceWeekendSimulationContextFactory
{
    Task<RaceWeekendSimulationContext> CreateAsync(
        Guid gameId,
        RaceWeekendContext weekend,
        CancellationToken ct = default);
}
