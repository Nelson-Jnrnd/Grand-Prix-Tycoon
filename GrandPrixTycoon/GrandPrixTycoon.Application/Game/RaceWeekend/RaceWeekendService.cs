using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Orchestrates the race weekend pipeline by coordinating context loading,
/// result resolution, rules-based scoring, championship application, and session state updates.
/// </summary>
public sealed class RaceWeekendService : IRaceWeekendService
{
    private readonly IGameSessionService _sessionService;
    private readonly ISeasonCalendarProvider _calendarProvider;
    private readonly ISeasonDetailsService _seasonDetailsService;
    private readonly IRaceWeekendSimulationContextFactory _simulationContextFactory;
    private readonly IRaceWeekendResolver _resolver;
    private readonly IChampionshipService _championshipService;
    private readonly IChampionshipRulesResolver _rulesResolver;
    private readonly IResultScorer _scorer;
    private readonly ISeasonCatalog _seasonCatalog;
    private readonly IFinanceService _financeService;
    private readonly ITimeProgressionService _timeProgressionService;

    public RaceWeekendService(
        IGameSessionService sessionService,
        ISeasonCalendarProvider calendarProvider,
        ISeasonDetailsService seasonDetailsService,
        IRaceWeekendSimulationContextFactory simulationContextFactory,
        IRaceWeekendResolver resolver,
        IChampionshipService championshipService,
        IChampionshipRulesResolver rulesResolver,
        IResultScorer scorer,
        ISeasonCatalog seasonCatalog,
        IFinanceService financeService,
        ITimeProgressionService timeProgressionService)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _calendarProvider = calendarProvider ?? throw new ArgumentNullException(nameof(calendarProvider));
        _seasonDetailsService = seasonDetailsService ?? throw new ArgumentNullException(nameof(seasonDetailsService));
        _simulationContextFactory = simulationContextFactory ?? throw new ArgumentNullException(nameof(simulationContextFactory));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _championshipService = championshipService ?? throw new ArgumentNullException(nameof(championshipService));
        _rulesResolver = rulesResolver ?? throw new ArgumentNullException(nameof(rulesResolver));
        _scorer = scorer ?? throw new ArgumentNullException(nameof(scorer));
        _seasonCatalog = seasonCatalog ?? throw new ArgumentNullException(nameof(seasonCatalog));
        _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
        _timeProgressionService = timeProgressionService ?? throw new ArgumentNullException(nameof(timeProgressionService));
    }

    public async Task<RaceWeekendContext> GetContextAsync(Guid gameId, int round, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var championship = await _championshipService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        if (championship.IsSeasonComplete)
            throw new InvalidOperationException("All rounds for the active season already have official results.");

        var expectedRound = championship.NextRound ?? (championship.CurrentRound + 1);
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

    /// <summary>
    /// Resolves qualifying and race positions, then applies championship scoring rules.
    /// Returns a fully scored result ready for display and finalization.
    /// </summary>
    public async Task<RaceWeekendResult> SimulateAsync(Guid gameId, int round, CancellationToken ct = default)
    {
        var context = await GetContextAsync(gameId, round, ct);
        var simulationContext = await _simulationContextFactory
            .CreateAsync(gameId, context, ct)
            .ConfigureAwait(false);
        var rawResult = _resolver.Resolve(simulationContext);

        // Apply championship scoring rules so the returned result is display-ready
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var season = await _seasonCatalog.FindByIdAsync(session.CurrentSeasonId, ct);
        var seasonYear = season?.Year ?? 0;

        var rules = await _rulesResolver.ResolveAsync(session.SeriesId, seasonYear, round, ct);
        if (rules is null)
            return rawResult;

        var scoredRace = _scorer.Score(rawResult.Race, SessionType.FeatureRace, rules);
        return rawResult with { Race = scoredRace };
    }

    /// <summary>
    /// Commits a scored result to the championship state, advances the session date,
    /// and marks the round complete. The result must have been produced by <see cref="SimulateAsync"/>.
    /// </summary>
    public async Task FinalizeAsync(Guid gameId, RaceWeekendResult result, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        // result.Race already has points scored from SimulateAsync — forward directly
        var driverEntries = result.Race.Results.Select(r => new OfficialDriverResultEntry(
            r.DriverPageId,
            r.DriverName,
            r.TeamId,
            r.TeamName,
            r.FinishPosition,
            r.PointsAwarded,
            r.IsClassified)).ToList();

        var teamEntries = result.Race.Results
            .GroupBy(r => (r.TeamId, r.TeamName))
            .Select(g => new OfficialTeamResultEntry(
                g.Key.TeamId,
                g.Key.TeamName,
                ChampionshipPosition: 0,
                PointsAwarded: g.Sum(x => x.PointsAwarded)))
            .OrderByDescending(r => r.PointsAwarded)
            .ThenBy(r => r.TeamName)
            .Select((r, index) => r with { ChampionshipPosition = index + 1 })
            .ToList();

        var payload = new OfficialRoundResult(
            session.CurrentSeasonId,
            result.Round,
            result.RaceId,
            result.RaceName,
            OfficialRoundResultStatus.Official,
            1,
            nameof(RaceWeekendService),
            driverEntries,
            teamEntries);

        await _championshipService.ApplyOfficialRoundResultAsync(gameId, payload, ct);

        // Process race weekend financial costs for all teams
        await _financeService.ProcessRaceWeekendCostsAsync(gameId, result.Round, result.RaceName, ct);

        var calendarItem = await FindCalendarItemAsync(session.CurrentSeasonId, result.Round, ct);
        var raceDate = calendarItem.Date ?? session.CurrentDate;

        await _timeProgressionService
            .AdvanceAfterRaceWeekendAsync(gameId, result.Round, raceDate, ct)
            .ConfigureAwait(false);
    }

    private async Task<CalendarItem> FindCalendarItemAsync(int seasonId, int round, CancellationToken ct)
    {
        var calendar = await _calendarProvider.GetDatedCalendarAsync(seasonId, ct);
        return calendar.FirstOrDefault(c => c.Round == round)
            ?? throw new InvalidOperationException($"No calendar item found for round {round}.");
    }
}
