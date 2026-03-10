using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game.Car;

public interface ICarSeedService
{
    /// <summary>
    /// Generates initial Mk1 parts for all teams in the session's season if no
    /// parts exist yet. Safe to call on every dashboard load.
    /// </summary>
    Task SeedIfEmptyAsync(GameSession session, CancellationToken ct = default);
}
