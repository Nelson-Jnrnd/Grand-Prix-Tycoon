using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Championship;

/// <summary>
/// Manages the active championship season state — official round application, standings, and season progress.
/// </summary>
public sealed class ChampionshipService : IChampionshipService
{
    private readonly IChampionshipRepository _repository;
    private readonly IGameSessionService _sessionService;
    private readonly ISeasonDetailsService _seasonDetailsService;
    private readonly ISeasonCalendarProvider _calendarProvider;

    public ChampionshipService(
        IChampionshipRepository repository,
        IGameSessionService sessionService,
        ISeasonDetailsService seasonDetailsService,
        ISeasonCalendarProvider calendarProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _seasonDetailsService = seasonDetailsService ?? throw new ArgumentNullException(nameof(seasonDetailsService));
        _calendarProvider = calendarProvider ?? throw new ArgumentNullException(nameof(calendarProvider));
    }

    public async Task<ChampionshipSnapshot> GetSnapshotAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var context = await LoadContextAsync(gameId, session, ct).ConfigureAwait(false);

        return BuildSnapshot(
            context.State,
            context.Rounds,
            context.DriverResults,
            context.TeamResults,
            context.Entries);
    }

    public async Task<ChampionshipApplyResult> ApplyOfficialRoundResultAsync(Guid gameId, OfficialRoundResult payload, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        if (payload.Status != OfficialRoundResultStatus.Official)
            throw new InvalidOperationException("Only official round results are supported in this version.");

        if (payload.ResultVersion != 1)
            throw new InvalidOperationException("Result amendments are not supported in this version.");

        if (payload.DriverResults.Count == 0)
            throw new InvalidOperationException("An official round result must contain driver results.");

        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var context = await LoadContextAsync(gameId, session, ct).ConfigureAwait(false);
        var previousSnapshot = BuildSnapshot(
            context.State,
            context.Rounds,
            context.DriverResults,
            context.TeamResults,
            context.Entries);

        ValidatePayload(payload, session, context);

        var teamResults = payload.TeamResults.Count > 0
            ? payload.TeamResults
            : BuildTeamResultsFromDriverResults(payload.DriverResults);

        var roundRecord = new OfficialRoundRecord(
            payload.SeasonId,
            payload.Round,
            payload.RaceId,
            payload.RaceName,
            payload.Status,
            payload.ResultVersion,
            payload.Source,
            DateTimeOffset.UtcNow);

        var driverResults = payload.DriverResults.Select(r => new OfficialDriverResult(
            payload.Round,
            r.DriverPageId,
            r.DriverName,
            r.TeamId,
            r.TeamName,
            r.FinishPosition,
            r.PointsAwarded,
            r.IsClassified)).ToList();

        var persistedTeamResults = teamResults.Select(r => new OfficialTeamResult(
            payload.Round,
            r.TeamId,
            r.TeamName,
            r.ChampionshipPosition,
            r.PointsAwarded)).ToList();

        var completedRounds = context.State.CompletedRounds + 1;
        var currentRound = Math.Max(context.State.CurrentRound, payload.Round);
        var seasonStatus = completedRounds >= context.State.TotalRounds
            ? ChampionshipSeasonStatus.Completed
            : ChampionshipSeasonStatus.InProgress;

        var updatedState = context.State with
        {
            CurrentRound = currentRound,
            CompletedRounds = completedRounds,
            Status = seasonStatus,
            LastAppliedRound = payload.Round,
            LastRaceId = payload.RaceId,
            LastRaceName = payload.RaceName,
            LastAppliedAt = roundRecord.AppliedAt
        };

        await _repository.ApplyOfficialRoundAsync(
            gameId,
            updatedState,
            roundRecord,
            driverResults,
            persistedTeamResults,
            ct).ConfigureAwait(false);

        await SyncSessionProjectionAsync(session, updatedState.CurrentRound, ct).ConfigureAwait(false);

        var updatedRounds = context.Rounds.Append(roundRecord).OrderBy(r => r.Round).ToList();
        var updatedDriverResults = context.DriverResults.Concat(driverResults).ToList();
        var updatedTeamResults = context.TeamResults.Concat(persistedTeamResults).ToList();
        var updatedSnapshot = BuildSnapshot(
            updatedState,
            updatedRounds,
            updatedDriverResults,
            updatedTeamResults,
            context.Entries);

        return new ChampionshipApplyResult(
            new OfficialRoundSummary(
                payload.Round,
                payload.RaceId,
                payload.RaceName,
                payload.Status,
                payload.ResultVersion,
                roundRecord.AppliedAt),
            previousSnapshot,
            updatedSnapshot,
            BuildDriverDeltas(previousSnapshot, updatedSnapshot, payload.DriverResults),
            BuildTeamDeltas(previousSnapshot, updatedSnapshot, teamResults));
    }

    public async Task FinalizeSeasonAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var context = await LoadContextAsync(gameId, session, ct).ConfigureAwait(false);

        if (context.State.CompletedRounds < context.State.TotalRounds)
        {
            throw new InvalidOperationException(
                $"Cannot finalize season {context.State.SeasonId} before all rounds are completed.");
        }

        if (context.State.Status == ChampionshipSeasonStatus.Finalized)
            return;

        var finalized = context.State with
        {
            CurrentRound = context.State.TotalRounds,
            CompletedRounds = context.State.TotalRounds,
            Status = ChampionshipSeasonStatus.Finalized,
            FinalizedAt = DateTimeOffset.UtcNow
        };

        await _repository.UpsertSeasonStateAsync(gameId, finalized, ct).ConfigureAwait(false);
        await SyncSessionProjectionAsync(session, finalized.CurrentRound, ct).ConfigureAwait(false);
    }

    public async Task<ChampionshipSeasonSummary> GetSeasonSummaryAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var context = await LoadContextAsync(gameId, session, ct).ConfigureAwait(false);
        var snapshot = BuildSnapshot(
            context.State,
            context.Rounds,
            context.DriverResults,
            context.TeamResults,
            context.Entries);

        return new ChampionshipSeasonSummary(
            snapshot.SeasonId,
            snapshot.Status,
            snapshot.IsSeasonFinalized,
            snapshot.TotalRounds,
            snapshot.CompletedRounds,
            snapshot.DriverStandings.FirstOrDefault(),
            snapshot.TeamStandings.FirstOrDefault(),
            snapshot.DriverStandings,
            snapshot.TeamStandings,
            snapshot.CompletedRoundsSummary);
    }

    private async Task<GameSession> GetSessionAsync(Guid gameId, CancellationToken ct)
    {
        return await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");
    }

    private async Task<LoadContext> LoadContextAsync(Guid gameId, GameSession session, CancellationToken ct)
    {
        var seasonId = session.CurrentSeasonId;

        var loadTask = _repository.LoadAsync(gameId, ct);
        var entriesTask = _seasonDetailsService.GetEntriesAsync(seasonId, ct);
        var calendarTask = _calendarProvider.GetDatedCalendarAsync(seasonId, ct);

        await Task.WhenAll(loadTask, entriesTask, calendarTask).ConfigureAwait(false);

        var persistence = await loadTask.ConfigureAwait(false);
        var entries = await entriesTask.ConfigureAwait(false);
        var calendar = await calendarTask.ConfigureAwait(false);

        var initialState = BuildInitialState(session, persistence.SeasonState, persistence.Rounds, calendar.Count);

        if (persistence.Rounds.Count == 0 && persistence.DriverResults.Count == 0)
        {
            var migrated = await _repository.TryMigrateLegacyAsync(gameId, initialState, ct).ConfigureAwait(false);
            if (migrated)
            {
                persistence = await _repository.LoadAsync(gameId, ct).ConfigureAwait(false);
                initialState = BuildInitialState(session, persistence.SeasonState, persistence.Rounds, calendar.Count);
            }
        }

        if (persistence.SeasonState is null)
        {
            await _repository.UpsertSeasonStateAsync(gameId, initialState, ct).ConfigureAwait(false);
        }
        else if (NeedsStateNormalization(initialState, persistence.SeasonState))
        {
            await _repository.UpsertSeasonStateAsync(gameId, initialState, ct).ConfigureAwait(false);
        }

        return new LoadContext(
            initialState,
            persistence.Rounds.OrderBy(r => r.Round).ToList(),
            persistence.DriverResults,
            persistence.TeamResults,
            entries,
            calendar);
    }

    private static bool NeedsStateNormalization(ChampionshipSeasonState normalized, ChampionshipSeasonState persisted)
    {
        return normalized.TotalRounds != persisted.TotalRounds
            || normalized.CompletedRounds != persisted.CompletedRounds
            || normalized.CurrentRound != persisted.CurrentRound
            || normalized.Status != persisted.Status
            || normalized.LastAppliedRound != persisted.LastAppliedRound
            || normalized.LastRaceId != persisted.LastRaceId
            || normalized.LastRaceName != persisted.LastRaceName;
    }

    private static ChampionshipSeasonState BuildInitialState(
        GameSession session,
        ChampionshipSeasonState? persisted,
        IReadOnlyList<OfficialRoundRecord> rounds,
        int totalRounds)
    {
        var completedRounds = rounds.Count;
        var currentRound = rounds.Count > 0 ? rounds.Max(r => r.Round) : 0;
        var status = completedRounds == 0
            ? ChampionshipSeasonStatus.NotStarted
            : completedRounds >= totalRounds
                ? persisted?.Status == ChampionshipSeasonStatus.Finalized
                    ? ChampionshipSeasonStatus.Finalized
                    : ChampionshipSeasonStatus.Completed
                : ChampionshipSeasonStatus.InProgress;

        return new ChampionshipSeasonState(
            session.CurrentSeasonId,
            totalRounds,
            currentRound,
            completedRounds,
            status,
            persisted?.FinalizedAt,
            rounds.LastOrDefault()?.Round,
            rounds.LastOrDefault()?.RaceId,
            rounds.LastOrDefault()?.RaceName,
            rounds.LastOrDefault()?.AppliedAt);
    }

    private static ChampionshipSnapshot BuildSnapshot(
        ChampionshipSeasonState state,
        IReadOnlyList<OfficialRoundRecord> rounds,
        IReadOnlyList<OfficialDriverResult> driverResults,
        IReadOnlyList<OfficialTeamResult> teamResults,
        IReadOnlyList<EntryWithDrivers> entries)
    {
        var completedRoundNumbers = rounds.Select(r => r.Round).OrderBy(r => r).ToList();
        var currentRound = completedRoundNumbers.LastOrDefault();
        var remainingRounds = Math.Max(state.TotalRounds - completedRoundNumbers.Count, 0);
        int? nextRound = remainingRounds > 0 ? currentRound + 1 : null;
        var summaries = rounds
            .OrderBy(r => r.Round)
            .Select(r => new OfficialRoundSummary(
                r.Round,
                r.RaceId,
                r.RaceName,
                r.Status,
                r.ResultVersion,
                r.AppliedAt))
            .ToList();

        var driverStandings = BuildDriverStandings(entries, driverResults);
        var teamStandings = BuildTeamStandings(entries, driverResults, teamResults);

        return new ChampionshipSnapshot(
            state.SeasonId,
            state.Status,
            currentRound,
            completedRoundNumbers.Count,
            state.TotalRounds,
            remainingRounds,
            nextRound,
            remainingRounds == 0,
            state.Status == ChampionshipSeasonStatus.Finalized,
            completedRoundNumbers,
            summaries,
            summaries.LastOrDefault(),
            driverStandings,
            teamStandings);
    }

    private static void ValidatePayload(
        OfficialRoundResult payload,
        GameSession session,
        LoadContext context)
    {
        if (payload.SeasonId != session.CurrentSeasonId)
        {
            throw new InvalidOperationException(
                $"Official round result season {payload.SeasonId} does not match active season {session.CurrentSeasonId}.");
        }

        if (payload.Round < 1 || payload.Round > context.State.TotalRounds)
        {
            throw new InvalidOperationException(
                $"Round {payload.Round} is outside the active season range 1-{context.State.TotalRounds}.");
        }

        var calendarItem = context.Calendar.FirstOrDefault(c => c.Round == payload.Round);
        if (calendarItem is null)
            throw new InvalidOperationException($"Round {payload.Round} does not exist in the active season calendar.");

        if (calendarItem.RaceId != payload.RaceId)
        {
            throw new InvalidOperationException(
                $"Round {payload.Round} expected race {calendarItem.RaceId}, got {payload.RaceId}.");
        }

        if (context.Rounds.Any(r => r.Round == payload.Round))
            throw new InvalidOperationException($"Round {payload.Round} has already been applied.");

        var expectedRound = context.State.CompletedRounds + 1;
        if (payload.Round != expectedRound)
        {
            throw new InvalidOperationException(
                $"Round {payload.Round} cannot be applied next. Expected round {expectedRound}.");
        }
    }

    private static IReadOnlyList<OfficialTeamResultEntry> BuildTeamResultsFromDriverResults(
        IReadOnlyList<OfficialDriverResultEntry> driverResults)
    {
        return driverResults
            .GroupBy(
                r => ResolveTeamKey(r.TeamId, r.TeamName),
                StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                return new OfficialTeamResultEntry(
                    first.TeamId,
                    first.TeamName,
                    ChampionshipPosition: 0,
                    PointsAwarded: g.Sum(x => x.PointsAwarded));
            })
            .OrderByDescending(r => r.PointsAwarded)
            .ThenBy(r => r.TeamName)
            .Select((r, index) => r with { ChampionshipPosition = index + 1 })
            .ToList();
    }

    private static IReadOnlyList<DriverStandingDelta> BuildDriverDeltas(
        ChampionshipSnapshot previousSnapshot,
        ChampionshipSnapshot updatedSnapshot,
        IReadOnlyList<OfficialDriverResultEntry> roundResults)
    {
        var previousByKey = previousSnapshot.DriverStandings.ToDictionary(
            row => ResolveDriverKey(row.PageId, row.DriverName),
            StringComparer.OrdinalIgnoreCase);
        var updatedByKey = updatedSnapshot.DriverStandings.ToDictionary(
            row => ResolveDriverKey(row.PageId, row.DriverName),
            StringComparer.OrdinalIgnoreCase);
        var pointsByDriver = roundResults.ToDictionary(
            result => ResolveDriverKey(result.DriverPageId, result.DriverName),
            result => result.PointsAwarded,
            StringComparer.OrdinalIgnoreCase);

        return updatedSnapshot.DriverStandings
            .Where(row => pointsByDriver.ContainsKey(ResolveDriverKey(row.PageId, row.DriverName)))
            .Select(row =>
            {
                var key = ResolveDriverKey(row.PageId, row.DriverName);
                var previous = previousByKey[key];
                return new DriverStandingDelta(
                    row.PageId,
                    row.DriverName,
                    previous.Rank,
                    row.Rank,
                    previous.Points,
                    row.Points,
                    pointsByDriver[key]);
            })
            .OrderBy(delta => delta.NewRank)
            .ToList();
    }

    private static IReadOnlyList<TeamStandingDelta> BuildTeamDeltas(
        ChampionshipSnapshot previousSnapshot,
        ChampionshipSnapshot updatedSnapshot,
        IReadOnlyList<OfficialTeamResultEntry> roundResults)
    {
        var previousByKey = previousSnapshot.TeamStandings.ToDictionary(
            row => ResolveTeamKey(row.TeamId, row.TeamName),
            StringComparer.OrdinalIgnoreCase);
        var pointsByTeam = roundResults.ToDictionary(
            result => ResolveTeamKey(result.TeamId, result.TeamName),
            result => result.PointsAwarded,
            StringComparer.OrdinalIgnoreCase);

        return updatedSnapshot.TeamStandings
            .Where(row => pointsByTeam.ContainsKey(ResolveTeamKey(row.TeamId, row.TeamName)))
            .Select(row =>
            {
                var key = ResolveTeamKey(row.TeamId, row.TeamName);
                var previous = previousByKey[key];
                return new TeamStandingDelta(
                    row.TeamId,
                    row.TeamName,
                    previous.Rank,
                    row.Rank,
                    previous.Points,
                    row.Points,
                    pointsByTeam[key]);
            })
            .OrderBy(delta => delta.NewRank)
            .ToList();
    }

    private async Task SyncSessionProjectionAsync(GameSession session, int targetRound, CancellationToken ct)
    {
        if (targetRound <= session.CurrentRound)
            return;

        session.CompleteRound(targetRound);
        await _sessionService.UpdateAsync(session, ct).ConfigureAwait(false);
    }

    private static IReadOnlyList<DriverStandingRow> BuildDriverStandings(
        IReadOnlyList<EntryWithDrivers> entries,
        IReadOnlyList<OfficialDriverResult> results)
    {
        var driverKeys = new Dictionary<string, (long? PageId, string Name)>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            foreach (var driver in entry.Drivers)
            {
                var key = ResolveDriverKey(driver.PageId, driver.DriverName);
                driverKeys.TryAdd(key, (driver.PageId, driver.DriverName));
            }
        }

        foreach (var result in results)
        {
            var key = ResolveDriverKey(result.DriverPageId, result.DriverName);
            driverKeys.TryAdd(key, (result.DriverPageId, result.DriverName));
        }

        var resultsByDriver = results
            .GroupBy(r => ResolveDriverKey(r.DriverPageId, r.DriverName))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var rows = new List<DriverStandingRow>();
        foreach (var (key, (pageId, name)) in driverKeys)
        {
            if (resultsByDriver.TryGetValue(key, out var driverResults))
            {
                rows.Add(new DriverStandingRow(
                    0,
                    pageId,
                    name,
                    driverResults.Sum(r => r.PointsAwarded),
                    driverResults.Count(r => r.FinishPosition == 1 && r.IsClassified),
                    driverResults.Count(r => r.FinishPosition is >= 1 and <= 3 && r.IsClassified),
                    driverResults.Count(r => r.IsClassified),
                    driverResults.Count(r => !r.IsClassified)));
            }
            else
            {
                rows.Add(new DriverStandingRow(0, pageId, name, 0, 0, 0, 0, 0));
            }
        }

        return RankStandings(
            rows,
            r => r.Points,
            r => r.Wins,
            r => r.Podiums,
            r => r.Finishes,
            r => r.DriverName,
            (row, rank) => row with { Rank = rank });
    }

    private static IReadOnlyList<TeamStandingRow> BuildTeamStandings(
        IReadOnlyList<EntryWithDrivers> entries,
        IReadOnlyList<OfficialDriverResult> driverResults,
        IReadOnlyList<OfficialTeamResult> teamResults)
    {
        var teamKeys = new Dictionary<string, (int? TeamId, string TeamName)>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var key = ResolveTeamKey(entry.TeamId, entry.TeamDisplayName);
            teamKeys.TryAdd(key, (entry.TeamId, entry.TeamDisplayName));
        }

        foreach (var result in teamResults)
        {
            var key = ResolveTeamKey(result.TeamId, result.TeamName);
            teamKeys.TryAdd(key, (result.TeamId, result.TeamName));
        }

        foreach (var result in driverResults)
        {
            var key = ResolveTeamKey(result.TeamId, result.TeamName);
            teamKeys.TryAdd(key, (result.TeamId, result.TeamName));
        }

        var resultsByTeam = teamResults
            .GroupBy(r => ResolveTeamKey(r.TeamId, r.TeamName))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var driverResultsByTeam = driverResults
            .GroupBy(r => ResolveTeamKey(r.TeamId, r.TeamName))
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        var rows = new List<TeamStandingRow>();
        foreach (var (key, (teamId, teamName)) in teamKeys)
        {
            driverResultsByTeam.TryGetValue(key, out var teamDriverResults);
            resultsByTeam.TryGetValue(key, out var officialTeamResults);

            rows.Add(new TeamStandingRow(
                0,
                teamId,
                teamName,
                officialTeamResults?.Sum(r => r.PointsAwarded) ?? 0m,
                teamDriverResults?.Count(r => r.FinishPosition == 1 && r.IsClassified) ?? 0,
                teamDriverResults?.Count(r => r.FinishPosition is >= 1 and <= 3 && r.IsClassified) ?? 0,
                teamDriverResults?.Count(r => r.IsClassified) ?? 0,
                teamDriverResults?.Count(r => !r.IsClassified) ?? 0));
        }

        return RankStandings(
            rows,
            r => r.Points,
            r => r.Wins,
            r => r.Podiums,
            r => r.Finishes,
            r => r.TeamName,
            (row, rank) => row with { Rank = rank });
    }

    private static IReadOnlyList<T> RankStandings<T>(
        List<T> rows,
        Func<T, decimal> getPoints,
        Func<T, int> getWins,
        Func<T, int> getPodiums,
        Func<T, int> getFinishes,
        Func<T, string> getName,
        Func<T, int, T> withRank)
    {
        return rows
            .OrderByDescending(getPoints)
            .ThenByDescending(getWins)
            .ThenByDescending(getPodiums)
            .ThenByDescending(getFinishes)
            .ThenBy(getName)
            .Select((row, index) => withRank(row, index + 1))
            .ToList();
    }

    private static string ResolveDriverKey(long? pageId, string name) =>
        pageId.HasValue ? $"pid:{pageId.Value}" : $"name:{name}";

    private static string ResolveTeamKey(int? teamId, string name) =>
        teamId.HasValue ? $"tid:{teamId.Value}" : $"name:{name}";

    private sealed record LoadContext(
        ChampionshipSeasonState State,
        IReadOnlyList<OfficialRoundRecord> Rounds,
        IReadOnlyList<OfficialDriverResult> DriverResults,
        IReadOnlyList<OfficialTeamResult> TeamResults,
        IReadOnlyList<EntryWithDrivers> Entries,
        IReadOnlyList<CalendarItem> Calendar);
}
