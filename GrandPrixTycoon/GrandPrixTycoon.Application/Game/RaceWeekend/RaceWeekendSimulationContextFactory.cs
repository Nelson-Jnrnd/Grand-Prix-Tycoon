using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class RaceWeekendSimulationContextFactory : IRaceWeekendSimulationContextFactory
{
    private readonly ICarRepository _carRepository;
    private readonly ITrackDemandProfileProvider _trackProfiles;
    private readonly IDriverPerformanceProfileFactory _driverProfiles;
    private readonly ISeriesSlugResolver _seriesSlugResolver;
    private readonly ISeriesSimulationProfileProvider _seriesProfiles;

    public RaceWeekendSimulationContextFactory(
        ICarRepository carRepository,
        ITrackDemandProfileProvider trackProfiles,
        IDriverPerformanceProfileFactory driverProfiles,
        ISeriesSlugResolver seriesSlugResolver,
        ISeriesSimulationProfileProvider seriesProfiles)
    {
        _carRepository = carRepository ?? throw new ArgumentNullException(nameof(carRepository));
        _trackProfiles = trackProfiles ?? throw new ArgumentNullException(nameof(trackProfiles));
        _driverProfiles = driverProfiles ?? throw new ArgumentNullException(nameof(driverProfiles));
        _seriesSlugResolver = seriesSlugResolver ?? throw new ArgumentNullException(nameof(seriesSlugResolver));
        _seriesProfiles = seriesProfiles ?? throw new ArgumentNullException(nameof(seriesProfiles));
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
        var entrants = new List<SimulationEntrant>();
        var snapshotCache = new Dictionary<int, CarSnapshot>();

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
                entrants.Add(new SimulationEntrant(
                    driver.PageId,
                    driver.DriverName,
                    entry.TeamId,
                    entry.TeamDisplayName,
                    entry.EntryId,
                    snapshot,
                    _driverProfiles.Create(gameId, weekend.RaceId, driver, entry.TeamId),
                    BuildNeutralSetupInput(),
                    BuildNeutralTireInput(),
                    BuildNeutralReliabilityInput()));
            }
        }

        return new RaceWeekendSimulationContext(
            gameId,
            weekend,
            seriesSlug,
            _trackProfiles.GetProfile(weekend),
            seriesProfile,
            entrants,
            StableRandom.Seed(gameId, weekend.Round, weekend.RaceId, weekend.RaceName));
    }

    private static CarSnapshot BuildFallbackSnapshot(int teamId)
    {
        var attributes = Enum
            .GetValues<CarAttribute>()
            .ToDictionary(attr => attr, _ => 50);

        return new CarSnapshot(teamId, attributes, 50, 50, []);
    }

    private static SetupBridgeInput BuildNeutralSetupInput() =>
        new(
            GlobalExtraction: 1.0,
            Consistency: 1.0,
            MinisectorOffsets: null);

    private static TireBridgeInput BuildNeutralTireInput() =>
        new(
            RaceRetention: 1.0,
            DegradationResistance: 1.0);

    private static ReliabilityBridgeInput BuildNeutralReliabilityInput() =>
        new(
            ReliabilityBuffer: 1.0,
            DeratingResistance: 1.0,
            FailureResistance: 1.0);
}
