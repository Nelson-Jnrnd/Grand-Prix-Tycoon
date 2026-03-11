using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Advances game time through the season timeline event by event.
/// </summary>
public sealed class TimeProgressionService : ITimeProgressionService
{
    private readonly IGameSessionService _sessionService;
    private readonly ISeasonCalendarProvider _calendarProvider;
    private readonly ISeasonCatalog _seasonCatalog;
    private readonly IFinanceService _financeService;
    private readonly ICarDevelopmentService _carDevelopmentService;

    public TimeProgressionService(
        IGameSessionService sessionService,
        ISeasonCalendarProvider calendarProvider,
        ISeasonCatalog seasonCatalog,
        IFinanceService financeService,
        ICarDevelopmentService carDevelopmentService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _calendarProvider = calendarProvider ?? throw new ArgumentNullException(nameof(calendarProvider));
        _seasonCatalog = seasonCatalog ?? throw new ArgumentNullException(nameof(seasonCatalog));
        _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
        _carDevelopmentService = carDevelopmentService ?? throw new ArgumentNullException(nameof(carDevelopmentService));
    }

    public async Task<AdvanceResult?> AdvanceAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var (events, _) = await BuildTimelineAsync(session, ct).ConfigureAwait(false);
        var nextEvent = FindNextEvent(events, session);

        if (nextEvent is null)
            return null;

        var previousDate = session.CurrentDate;
        session.AdvanceTo(nextEvent.Date);

        // Process monthly financial obligations for any months crossed
        await _financeService.ProcessMonthlyObligationsAsync(gameId, previousDate, session.CurrentDate, ct)
            .ConfigureAwait(false);

        // Progress development projects — complete any that became due in this advance
        await _carDevelopmentService
            .ProcessDevelopmentProgressAsync(gameId, previousDate, session.CurrentDate, ct)
            .ConfigureAwait(false);

        switch (nextEvent.Type)
        {
            case SeasonEventType.SeasonStart:
                session.SetPhase(SeasonPhase.InSeason);
                break;
            case SeasonEventType.RaceWeekend:
                throw new InvalidOperationException(
                    "Race weekends must be resolved through the race weekend pipeline. " +
                    "Use IRaceWeekendService instead.");
            case SeasonEventType.SeasonEnd:
                session.SetPhase(SeasonPhase.PostSeason);
                break;
        }

        await _sessionService.UpdateAsync(session, ct).ConfigureAwait(false);

        return new AdvanceResult(nextEvent, previousDate, session.CurrentDate);
    }

    public async Task<SeasonProgressInfo> GetProgressAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var (events, totalRounds) = await BuildTimelineAsync(session, ct).ConfigureAwait(false);

        var completed = new List<SeasonEvent>();
        var upcoming = new List<SeasonEvent>();
        SeasonEvent? nextEvent = null;

        foreach (var e in events)
        {
            if (IsCompleted(e, session))
            {
                completed.Add(e);
            }
            else if (nextEvent is null)
            {
                nextEvent = e;
            }
            else
            {
                upcoming.Add(e);
            }
        }

        return new SeasonProgressInfo(
            session.Phase,
            session.CurrentRound,
            totalRounds,
            session.CurrentDate,
            nextEvent,
            upcoming,
            completed);
    }

    private async Task<(IReadOnlyList<SeasonEvent> Events, int TotalRounds)> BuildTimelineAsync(
        GameSession session, CancellationToken ct)
    {
        var calendar = await _calendarProvider.GetDatedCalendarAsync(session.CurrentSeasonId, ct)
            .ConfigureAwait(false);

        var season = await _seasonCatalog.FindByIdAsync(session.CurrentSeasonId, ct)
            .ConfigureAwait(false);

        var year = season?.Year ?? session.CurrentDate.Year;
        var events = SeasonEvent.BuildTimeline(calendar, year);
        var totalRounds = calendar.Count(c => c.Date.HasValue);

        return (events, totalRounds);
    }

    private static SeasonEvent? FindNextEvent(IReadOnlyList<SeasonEvent> events, GameSession session)
    {
        foreach (var e in events)
        {
            if (!IsCompleted(e, session))
                return e;
        }
        return null;
    }

    private static bool IsCompleted(SeasonEvent e, GameSession session) => e.Type switch
    {
        SeasonEventType.SeasonStart => session.Phase >= SeasonPhase.InSeason,
        SeasonEventType.RaceWeekend => e.Round.HasValue && e.Round.Value <= session.CurrentRound,
        SeasonEventType.SeasonEnd => session.Phase >= SeasonPhase.PostSeason,
        _ => false
    };
}
