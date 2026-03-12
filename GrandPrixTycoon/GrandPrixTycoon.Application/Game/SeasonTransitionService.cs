using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Championship;

namespace GrandPrixTycoon.Application.Game;

public sealed class SeasonTransitionService : ISeasonTransitionService
{
    private readonly IGameSessionService _sessionService;
    private readonly IInboxService _inboxService;
    private readonly IChampionshipService _championshipService;

    public SeasonTransitionService(
        IGameSessionService sessionService,
        IInboxService inboxService,
        IChampionshipService championshipService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _inboxService = inboxService ?? throw new ArgumentNullException(nameof(inboxService));
        _championshipService = championshipService ?? throw new ArgumentNullException(nameof(championshipService));
    }

    public async Task<IReadOnlyList<AdvanceWarning>> ProcessSeasonEndAsync(
        Guid gameId,
        DateOnly checkpointDate,
        CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        await _championshipService.FinalizeSeasonAsync(gameId, ct).ConfigureAwait(false);
        var seasonSummary = await _championshipService.GetSeasonSummaryAsync(gameId, ct).ConfigureAwait(false);
        var driverChampion = seasonSummary.DriverChampion?.DriverName ?? "No driver champion";
        var teamChampion = seasonSummary.TeamChampion?.TeamName ?? "No team champion";
        var warning = new AdvanceWarning(
            "Season complete",
            $"The {checkpointDate.Year} season has ended. Drivers: {driverChampion}. Teams: {teamChampion}. Review the standings, finances, and contracts before future transition work is added.",
            "Info");

        await _inboxService.AddItemAsync(
            gameId,
            session.TeamId,
            "Season complete",
            warning.Message,
            warning.Severity,
            "standings",
            ct).ConfigureAwait(false);

        return [warning];
    }
}
