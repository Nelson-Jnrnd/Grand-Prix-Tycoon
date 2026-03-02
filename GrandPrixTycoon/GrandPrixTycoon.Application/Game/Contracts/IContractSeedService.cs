using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game.Contracts
{
    public interface IContractSeedService
    {
        /// <summary>
        /// Seeds default driver contracts for all teams in the current season
        /// if the game has no contracts yet. Safe to call on every load.
        /// </summary>
        Task SeedIfEmptyAsync(GameSession session, CancellationToken ct = default);
    }
}
