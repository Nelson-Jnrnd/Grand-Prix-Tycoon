using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game.Staff;

public interface IStaffSeedService
{
    Task SeedIfEmptyAsync(GameSession session, CancellationToken ct = default);
}
