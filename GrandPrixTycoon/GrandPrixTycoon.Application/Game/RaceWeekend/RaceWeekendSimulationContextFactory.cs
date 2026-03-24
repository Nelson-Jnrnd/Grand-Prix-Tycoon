using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class RaceWeekendSimulationContextFactory : IRaceWeekendSimulationContextFactory
{
    private readonly ICarRepository _carRepository;
    private readonly IDriverStep8StateRepository _driverStep8StateRepository;
    private readonly ITrackDemandProfileProvider _trackProfiles;
    private readonly IDriverPerformanceProfileFactory _driverProfiles;
    private readonly ISeriesSlugResolver _seriesSlugResolver;
    private readonly ISeriesSimulationProfileProvider _seriesProfiles;
    private readonly IWeekendWeatherTruthResolver _weekendWeatherTruthResolver;

    public RaceWeekendSimulationContextFactory(
        ICarRepository carRepository,
        IDriverStep8StateRepository driverStep8StateRepository,
        ITrackDemandProfileProvider trackProfiles,
        IDriverPerformanceProfileFactory driverProfiles,
        ISeriesSlugResolver seriesSlugResolver,
        ISeriesSimulationProfileProvider seriesProfiles,
        IWeekendWeatherTruthResolver weekendWeatherTruthResolver)
    {
        _carRepository = carRepository ?? throw new ArgumentNullException(nameof(carRepository));
        _driverStep8StateRepository = driverStep8StateRepository ?? throw new ArgumentNullException(nameof(driverStep8StateRepository));
        _trackProfiles = trackProfiles ?? throw new ArgumentNullException(nameof(trackProfiles));
        _driverProfiles = driverProfiles ?? throw new ArgumentNullException(nameof(driverProfiles));
        _seriesSlugResolver = seriesSlugResolver ?? throw new ArgumentNullException(nameof(seriesSlugResolver));
        _seriesProfiles = seriesProfiles ?? throw new ArgumentNullException(nameof(seriesProfiles));
        _weekendWeatherTruthResolver = weekendWeatherTruthResolver ?? throw new ArgumentNullException(nameof(weekendWeatherTruthResolver));
    }

    public async Task<RaceWeekendSimulationContext> CreateAsync(
        Guid gameId,
        RaceWeekendContext weekend,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(weekend);

        var seriesSlug = await _seriesSlugResolver.ResolveSlugAsync(weekend.SeriesId, ct).ConfigureAwait(false)
            ?? "default";
        var seriesProfile = _seriesProfiles.GetProfile(seriesSlug);
        var trackProfile = _trackProfiles.GetProfile(weekend);
        var weekendWeatherTruth = _weekendWeatherTruthResolver.Resolve(gameId, weekend, seriesSlug);
        var entrants = new List<SimulationEntrant>();
        var snapshotCache = new Dictionary<int, CarSnapshot>();
        var persistedDynamicStates = await _driverStep8StateRepository
            .GetDynamicStatesAsync(
                gameId,
                weekend.Entries
                    .SelectMany(static entry => entry.Drivers)
                    .Select(static driver => driver.PageId)
                    .Where(static driverPageId => driverPageId.HasValue)
                    .Select(static driverPageId => driverPageId!.Value)
                    .Distinct()
                    .ToArray(),
                ct)
            .ConfigureAwait(false);

        foreach (var entry in weekend.Entries)
        {
            CarSnapshot snapshot;
            if (entry.TeamId is int teamId)
            {
                if (!snapshotCache.TryGetValue(teamId, out snapshot!))
                {
                    var parts = await _carRepository
                        .GetPartsForTeamAsync(gameId, teamId, ct)
                        .ConfigureAwait(false);

                    snapshot = parts.Count > 0
                        ? CarPerformanceCalculator.Calculate(teamId, parts)
                        : BuildFallbackSnapshot(teamId);

                    snapshotCache[teamId] = snapshot;
                }
            }
            else
            {
                snapshot = BuildFallbackSnapshot(0);
            }

            foreach (var driver in entry.Drivers)
            {
                var foundation = _driverProfiles.Create(
                    gameId,
                    weekend,
                    seriesSlug,
                    trackProfile,
                    seriesProfile,
                    driver,
                    entry.TeamId,
                    entry.TeamDisplayName,
                    snapshot);

                if (driver.PageId is long driverPageId &&
                    persistedDynamicStates.TryGetValue(driverPageId, out var persistedDynamicState))
                {
                    foundation = foundation.WithDriver(foundation.Driver with
                    {
                        DynamicState = persistedDynamicState.DynamicState
                    });
                }

                entrants.Add(new SimulationEntrant(
                    driver.PageId,
                    driver.DriverName,
                    entry.TeamId,
                    entry.TeamDisplayName,
                    entry.EntryId,
                    snapshot,
                    foundation));
            }
        }

        return new RaceWeekendSimulationContext(
            gameId,
            weekend,
            seriesSlug,
            trackProfile,
            seriesProfile,
            entrants,
            StableRandom.Seed(gameId, weekend.Round, weekend.RaceId, weekend.RaceName),
            weekendWeatherTruth);
    }

    private static CarSnapshot BuildFallbackSnapshot(int teamId)
    {
        var attributes = Enum
            .GetValues<CarAttribute>()
            .ToDictionary(attr => attr, _ => 50);

        return new CarSnapshot(teamId, attributes, 50, 50, []);
    }
}
