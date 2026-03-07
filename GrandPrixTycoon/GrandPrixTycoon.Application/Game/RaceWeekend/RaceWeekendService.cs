using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Orchestrates the race weekend pipeline by coordinating context loading,
/// result resolution, championship application, and session state updates.
/// </summary>
public sealed class RaceWeekendService : IRaceWeekendService
{
    private readonly IGameSessionService _sessionService;
    private readonly ISeasonCalendarProvider _calendarProvider;
    private readonly ISeasonDetailsService _seasonDetailsService;
    private readonly IRaceWeekendResolver _resolver;
    private readonly IChampionshipService _championshipService;

    public RaceWeekendService(
        IGameSessionService sessionService,
        ISeasonCalendarProvider calendarProvider,
        ISeasonDetailsService seasonDetailsService,
        IRaceWeekendResolver resolver,
        IChampionshipService championshipService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _calendarProvider = calendarProvider ?? throw new ArgumentNullException(nameof(calendarProvider));
        _seasonDetailsService = seasonDetailsService ?? throw new ArgumentNullException(nameof(seasonDetailsService));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _championshipService = championshipService ?? throw new ArgumentNullException(nameof(championshipService));
    }

    public async Task<RaceWeekendContext> GetContextAsync(Guid gameId, int round, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var expectedRound = session.CurrentRound + 1;
        if (round != expectedRound)
            throw new InvalidOperationException(
                $"Requested round {round} but the next expected round is {expectedRound}.");

        var calendarItem = await FindCalendarItemAsync(session.CurrentSeasonId, round, ct);
        var entries = await _seasonDetailsService.GetEntriesAsync(session.CurrentSeasonId, ct);

        return new RaceWeekendContext(
            calendarItem.Round,
            calendarItem.RaceId,
            calendarItem.RaceName,
            calendarItem.TrackName,
            calendarItem.Country,
            calendarItem.Locality,
            calendarItem.Date ?? session.CurrentDate,
            entries);
    }

    public async Task<RaceWeekendResult> SimulateAsync(Guid gameId, int round, CancellationToken ct = default)
    {
        var context = await GetContextAsync(gameId, round, ct);
        return _resolver.Resolve(context.Round, context.RaceId, context.RaceName, context.Entries);
    }

    public async Task FinalizeAsync(Guid gameId, RaceWeekendResult result, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        // Convert race classification to the championship payload format
        var driverEntries = result.Race.Results.Select(r => new DriverResultEntry(
            r.DriverPageId,
            r.DriverName,
            r.TeamId,
            r.TeamName,
            r.FinishPosition,
            r.PointsAwarded,
            r.IsClassified)).ToList();

        var payload = new RaceResultPayload(
            result.Round,
            result.RaceId,
            result.RaceName,
            driverEntries);

        // Apply results to championship state
        await _championshipService.ApplyRaceResultAsync(gameId, payload, ct);

        // Advance session date and complete the round
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var calendarItem = await FindCalendarItemAsync(session.CurrentSeasonId, result.Round, ct);
        var raceDate = calendarItem.Date ?? session.CurrentDate;

        if (raceDate > session.CurrentDate)
            session.AdvanceTo(raceDate);

        session.CompleteRound(result.Round);
        await _sessionService.UpdateAsync(session, ct);
    }

    private async Task<CalendarItem> FindCalendarItemAsync(int seasonId, int round, CancellationToken ct)
    {
        var calendar = await _calendarProvider.GetDatedCalendarAsync(seasonId, ct);
        return calendar.FirstOrDefault(c => c.Round == round)
            ?? throw new InvalidOperationException($"No calendar item found for round {round}.");
    }
}
