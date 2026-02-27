using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Application.Series;
using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game;

public sealed class GameSessionService : IGameSessionService
{
    private readonly IGameSessionRepository _repository;
    private readonly ISeriesCatalog _seriesCatalog;
    private readonly ISeriesOverviewService _seriesOverviewService;
    private readonly ISeasonDetailsService _seasonDetailsService;

    public GameSessionService(
        IGameSessionRepository repository,
        ISeriesCatalog seriesCatalog,
        ISeriesOverviewService seriesOverviewService,
        ISeasonDetailsService seasonDetailsService)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _seriesCatalog = seriesCatalog ?? throw new ArgumentNullException(nameof(seriesCatalog));
        _seriesOverviewService = seriesOverviewService ?? throw new ArgumentNullException(nameof(seriesOverviewService));
        _seasonDetailsService = seasonDetailsService ?? throw new ArgumentNullException(nameof(seasonDetailsService));
    }

    public async Task<GameSession?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await _repository.GetByIdAsync(id, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<GameSessionSummary>> GetAllAsync(CancellationToken ct = default)
    {
        var sessions = await _repository.GetAllAsync(ct).ConfigureAwait(false);
        var summaries = new List<GameSessionSummary>();

        foreach (var session in sessions)
        {
            var seasonSummary = await _seasonDetailsService.GetSeasonSummaryAsync(session.CurrentSeasonId, ct).ConfigureAwait(false);
            var year = seasonSummary?.Year ?? session.CurrentDate.Year;
            summaries.Add(GameSessionSummary.FromDomain(session, year));
        }

        return summaries;
    }

    public async Task<GameSession> CreateAsync(CreateGameRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Get series info
        var series = await _seriesCatalog.FindByIdAsync(request.SeriesId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Series {request.SeriesId} not found.");

        // Get most recent season for the series
        var seasons = await _seriesOverviewService.GetSeasonsForSeriesAsync(request.SeriesId, ct).ConfigureAwait(false);
        var latestSeason = seasons.FirstOrDefault()
            ?? throw new InvalidOperationException($"No seasons found for series {request.SeriesId}.");

        // Get team info from standings
        var standings = await _seasonDetailsService.GetTeamStandingsAsync(latestSeason.Id, ct).ConfigureAwait(false);
        var team = standings.FirstOrDefault(s => s.TeamId == request.TeamId)
            ?? throw new InvalidOperationException($"Team {request.TeamId} not found in season.");

        // Create the game session - start at beginning of season year
        var startDate = new DateOnly(latestSeason.Year, 1, 1);

        var session = GameSession.Create(
            request.GameName,
            series.Id,
            series.Name,
            request.TeamId,
            team.TeamName,
            latestSeason.Id,
            startDate);

        await _repository.AddAsync(session, ct).ConfigureAwait(false);

        return session;
    }

    public async Task UpdateAsync(GameSession session, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        await _repository.UpdateAsync(session, ct).ConfigureAwait(false);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await _repository.DeleteAsync(id, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<SeriesSelectionItem>> GetAvailableSeriesAsync(CancellationToken ct = default)
    {
        var summaries = await _seriesCatalog.GetAllSummariesAsync(ct).ConfigureAwait(false);

        // Filter to active series (within last 2 years) and get team counts
        var currentYear = DateTime.Now.Year;
        var items = new List<SeriesSelectionItem>();

        foreach (var s in summaries.Where(s => s.LastYear >= currentYear - 1))
        {
            var stats = await _seriesOverviewService.GetLatestSeasonStatsAsync(s.Id, ct).ConfigureAwait(false);
            items.Add(new SeriesSelectionItem(
                s.Id,
                s.Name,
                s.Tier,
                s.Region,
                stats?.TeamCount ?? 0,
                s.LastYear ?? currentYear));
        }

        return items.OrderBy(i => i.Tier ?? 99).ThenBy(i => i.Name).ToList();
    }

    public async Task<IReadOnlyList<TeamSelectionItem>> GetTeamsForSeriesAsync(int seriesId, CancellationToken ct = default)
    {
        // Get the most recent season for this series
        var seasons = await _seriesOverviewService.GetSeasonsForSeriesAsync(seriesId, ct).ConfigureAwait(false);
        var latestSeason = seasons.FirstOrDefault();

        if (latestSeason is null)
            return Array.Empty<TeamSelectionItem>();

        // Get team standings for the season
        var standings = await _seasonDetailsService.GetTeamStandingsAsync(latestSeason.Id, ct).ConfigureAwait(false);

        // Get entries with drivers for the season
        var entries = await _seasonDetailsService.GetEntriesAsync(latestSeason.Id, ct).ConfigureAwait(false);
        var driversByTeam = entries
            .Where(e => e.TeamId.HasValue)
            .GroupBy(e => e.TeamId!.Value)
            .ToDictionary(
                g => g.Key,
                g => g.SelectMany(e => e.Drivers.Select(d => d.DriverName)).Distinct().ToList());

        return standings
            .Where(s => s.TeamId.HasValue)
            .Select((s, index) => new TeamSelectionItem(
                s.TeamId!.Value,
                s.TeamName,
                driversByTeam.GetValueOrDefault(s.TeamId.Value, []),
                s.Points,
                index + 1))
            .ToList();
    }
}
