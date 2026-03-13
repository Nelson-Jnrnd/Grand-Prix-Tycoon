using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Staff;
using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game;

public sealed class GameSessionBootstrapService : IGameSessionBootstrapService
{
    private readonly IGameSessionService _gameSessionService;
    private readonly IContractSeedService _contractSeedService;
    private readonly IFinanceSeedService _financeSeedService;
    private readonly IStaffSeedService _staffSeedService;
    private readonly ICarSeedService _carSeedService;

    public GameSessionBootstrapService(
        IGameSessionService gameSessionService,
        IContractSeedService contractSeedService,
        IFinanceSeedService financeSeedService,
        IStaffSeedService staffSeedService,
        ICarSeedService carSeedService)
    {
        _gameSessionService = gameSessionService ?? throw new ArgumentNullException(nameof(gameSessionService));
        _contractSeedService = contractSeedService ?? throw new ArgumentNullException(nameof(contractSeedService));
        _financeSeedService = financeSeedService ?? throw new ArgumentNullException(nameof(financeSeedService));
        _staffSeedService = staffSeedService ?? throw new ArgumentNullException(nameof(staffSeedService));
        _carSeedService = carSeedService ?? throw new ArgumentNullException(nameof(carSeedService));
    }

    public async Task<GameSession?> EnterGameAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _gameSessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false);
        if (session is null)
            return null;

        session.MarkAsPlayed();
        await _gameSessionService.UpdateAsync(session, ct).ConfigureAwait(false);

        await _contractSeedService.SeedIfEmptyAsync(session, ct).ConfigureAwait(false);
        await _financeSeedService.SeedIfEmptyAsync(session, ct).ConfigureAwait(false);
        await _staffSeedService.SeedIfEmptyAsync(session, ct).ConfigureAwait(false);
        await _carSeedService.SeedIfEmptyAsync(session, ct).ConfigureAwait(false);

        return session;
    }
}
