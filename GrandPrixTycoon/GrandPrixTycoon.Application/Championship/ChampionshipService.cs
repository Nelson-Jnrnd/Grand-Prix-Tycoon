using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Championship;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Championship;

/// <summary>
/// Manages the active championship season state — standings, completed races, and result application.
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
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var seasonId = session.CurrentSeasonId;

        // Fetch all data in parallel
        var completedRacesTask = _repository.GetCompletedRacesAsync(gameId, ct);
        var allResultsTask = _repository.GetAllResultsAsync(gameId, ct);
        var entriesTask = _seasonDetailsService.GetEntriesAsync(seasonId, ct);
        var calendarTask = _calendarProvider.GetDatedCalendarAsync(seasonId, ct);

        await Task.WhenAll(completedRacesTask, allResultsTask, entriesTask, calendarTask);

        var completedRaces = await completedRacesTask;
        var allResults = await allResultsTask;
        var entries = await entriesTask;
        var calendar = await calendarTask;

        var completedRoundNumbers = completedRaces.Select(r => r.Round).OrderBy(r => r).ToList();
        var totalRounds = calendar.Count;

        var driverStandings = BuildDriverStandings(entries, allResults);
        var teamStandings = BuildTeamStandings(entries, allResults);

        return new ChampionshipSnapshot(
            seasonId,
            completedRaces.Count,
            totalRounds,
            completedRoundNumbers,
            driverStandings,
            teamStandings);
    }

    public async Task ApplyRaceResultAsync(Guid gameId, RaceResultPayload payload, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(payload);

        if (await _repository.IsRoundCompletedAsync(gameId, payload.Round, ct))
            throw new InvalidOperationException($"Round {payload.Round} has already been completed.");

        var completedRace = new CompletedRace(
            payload.Round,
            payload.RaceId,
            payload.RaceName,
            DateTimeOffset.UtcNow);

        var results = payload.Results.Select(r => new DriverRaceResult(
            payload.Round,
            r.DriverPageId,
            r.DriverName,
            r.TeamId,
            r.TeamName,
            r.FinishPosition,
            r.PointsAwarded,
            r.IsClassified)).ToList();

        await _repository.AddRaceResultAsync(gameId, completedRace, results, ct);
    }

    private static IReadOnlyList<DriverStandingRow> BuildDriverStandings(
        IReadOnlyList<EntryWithDrivers> entries,
        IReadOnlyList<DriverRaceResult> results)
    {
        // Collect all known drivers from entries (participants)
        var driverKeys = new Dictionary<string, (long? PageId, string Name)>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            foreach (var driver in entry.Drivers)
            {
                var key = ResolveDriverKey(driver.PageId, driver.DriverName);
                driverKeys.TryAdd(key, (driver.PageId, driver.DriverName));
            }
        }

        // Also include any drivers that appear in results but not in entries
        foreach (var result in results)
        {
            var key = ResolveDriverKey(result.DriverPageId, result.DriverName);
            driverKeys.TryAdd(key, (result.DriverPageId, result.DriverName));
        }

        // Group results by driver
        var resultsByDriver = results
            .GroupBy(r => ResolveDriverKey(r.DriverPageId, r.DriverName))
            .ToDictionary(g => g.Key, g => g.ToList());

        // Build standings
        var rows = new List<DriverStandingRow>();
        foreach (var (key, (pageId, name)) in driverKeys)
        {
            if (resultsByDriver.TryGetValue(key, out var driverResults))
            {
                rows.Add(new DriverStandingRow(
                    Rank: 0,
                    PageId: pageId,
                    DriverName: name,
                    Points: driverResults.Sum(r => r.PointsAwarded),
                    Wins: driverResults.Count(r => r.FinishPosition == 1 && r.IsClassified),
                    Podiums: driverResults.Count(r => r.FinishPosition is >= 1 and <= 3 && r.IsClassified),
                    Finishes: driverResults.Count(r => r.IsClassified),
                    NonClassified: driverResults.Count(r => !r.IsClassified)));
            }
            else
            {
                rows.Add(new DriverStandingRow(
                    Rank: 0,
                    PageId: pageId,
                    DriverName: name,
                    Points: 0,
                    Wins: 0,
                    Podiums: 0,
                    Finishes: 0,
                    NonClassified: 0));
            }
        }

        return RankStandings(rows,
            r => r.Points, r => r.Wins, r => r.Podiums, r => r.Finishes, r => r.DriverName,
            (r, rank) => r with { Rank = rank });
    }

    private static IReadOnlyList<TeamStandingRow> BuildTeamStandings(
        IReadOnlyList<EntryWithDrivers> entries,
        IReadOnlyList<DriverRaceResult> results)
    {
        // Collect all known teams from entries
        var teamKeys = new Dictionary<string, (int? TeamId, string TeamName)>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var key = ResolveTeamKey(entry.TeamId, entry.TeamDisplayName);
            teamKeys.TryAdd(key, (entry.TeamId, entry.TeamDisplayName));
        }

        // Also include any teams that appear in results but not in entries
        foreach (var result in results)
        {
            var key = ResolveTeamKey(result.TeamId, result.TeamName);
            teamKeys.TryAdd(key, (result.TeamId, result.TeamName));
        }

        // Group results by team
        var resultsByTeam = results
            .GroupBy(r => ResolveTeamKey(r.TeamId, r.TeamName))
            .ToDictionary(g => g.Key, g => g.ToList());

        // Build standings
        var rows = new List<TeamStandingRow>();
        foreach (var (key, (teamId, teamName)) in teamKeys)
        {
            if (resultsByTeam.TryGetValue(key, out var teamResults))
            {
                rows.Add(new TeamStandingRow(
                    Rank: 0,
                    TeamId: teamId,
                    TeamName: teamName,
                    Points: teamResults.Sum(r => r.PointsAwarded),
                    Wins: teamResults.Count(r => r.FinishPosition == 1 && r.IsClassified),
                    Podiums: teamResults.Count(r => r.FinishPosition is >= 1 and <= 3 && r.IsClassified),
                    Finishes: teamResults.Count(r => r.IsClassified),
                    NonClassified: teamResults.Count(r => !r.IsClassified)));
            }
            else
            {
                rows.Add(new TeamStandingRow(
                    Rank: 0,
                    TeamId: teamId,
                    TeamName: teamName,
                    Points: 0,
                    Wins: 0,
                    Podiums: 0,
                    Finishes: 0,
                    NonClassified: 0));
            }
        }

        return RankStandings(rows,
            r => r.Points, r => r.Wins, r => r.Podiums, r => r.Finishes, r => r.TeamName,
            (r, rank) => r with { Rank = rank });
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
        var sorted = rows
            .OrderByDescending(getPoints)
            .ThenByDescending(getWins)
            .ThenByDescending(getPodiums)
            .ThenByDescending(getFinishes)
            .ThenBy(getName)
            .ToList();

        return sorted.Select((r, i) => withRank(r, i + 1)).ToList();
    }

    private static string ResolveDriverKey(long? pageId, string name) =>
        pageId.HasValue ? $"pid:{pageId.Value}" : $"name:{name}";

    private static string ResolveTeamKey(int? teamId, string name) =>
        teamId.HasValue ? $"tid:{teamId.Value}" : $"name:{name}";
}
