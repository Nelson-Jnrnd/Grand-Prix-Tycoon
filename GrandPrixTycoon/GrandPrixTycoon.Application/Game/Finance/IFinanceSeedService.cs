using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game.Finance;

public interface IFinanceSeedService
{
    Task SeedIfEmptyAsync(GameSession session, CancellationToken ct = default);
}
