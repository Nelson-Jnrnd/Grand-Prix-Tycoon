using GrandPrixTycoon.Application.Game.Inbox;

namespace GrandPrixTycoon.Application.Game;

public sealed class SeasonTransitionService : ISeasonTransitionService
{
    private readonly IGameSessionService _sessionService;
    private readonly IInboxService _inboxService;

    public SeasonTransitionService(
        IGameSessionService sessionService,
        IInboxService inboxService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _inboxService = inboxService ?? throw new ArgumentNullException(nameof(inboxService));
    }

    public async Task<IReadOnlyList<AdvanceWarning>> ProcessSeasonEndAsync(
        Guid gameId,
        DateOnly checkpointDate,
        CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var warning = new AdvanceWarning(
            "Season complete",
            $"The {checkpointDate.Year} season has ended. Review the standings, finances, and contracts before future transition work is added.",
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
