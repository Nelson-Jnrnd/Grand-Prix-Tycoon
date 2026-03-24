using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend;

public sealed class RaceWeekendSimulationContextFactoryWeatherTests
{
    [Fact]
    public async Task CreateAsync_ResolvesWeatherTruthOnceAndStoresItOnContext()
    {
        var weekendTruth = new WeekendWeatherTruth(
            98765,
            new Dictionary<SessionType, SessionWeatherTruth>
            {
                [SessionType.Qualifying] = new(SurfaceStateClass.Damp, 0.15d, 0d, 0.95d),
                [SessionType.FeatureRace] = new(SurfaceStateClass.Wet, 0.55d, 0.10d, 0.82d)
            });
        var weatherResolver = new CountingWeekendWeatherTruthResolver(weekendTruth);
        var factory = new RaceWeekendSimulationContextFactory(
            new NoOpCarRepository(),
            new NoOpDriverStep8StateRepository(),
            new FixedTrackDemandProfileProvider(),
            new NeverUsedDriverPerformanceProfileFactory(),
            new FixedSeriesSlugResolver(),
            new FixedSeriesSimulationProfileProvider(),
            weatherResolver);

        var context = await factory.CreateAsync(
            Guid.Parse("55555555-5555-5555-5555-555555555555"),
            DriverModel.DriverSimulationTestData.CreateWeekend());

        Assert.Equal(1, weatherResolver.CallCount);
        Assert.Equal(weekendTruth, context.WeekendWeatherTruth);
        Assert.Empty(context.Entrants);
    }

    private sealed class CountingWeekendWeatherTruthResolver : IWeekendWeatherTruthResolver
    {
        private readonly WeekendWeatherTruth _weekendWeatherTruth;

        public CountingWeekendWeatherTruthResolver(WeekendWeatherTruth weekendWeatherTruth)
        {
            _weekendWeatherTruth = weekendWeatherTruth;
        }

        public int CallCount { get; private set; }

        public WeekendWeatherTruth Resolve(Guid gameId, RaceWeekendContext weekend, string seriesSlug)
        {
            CallCount++;
            return _weekendWeatherTruth;
        }
    }

    private sealed class FixedTrackDemandProfileProvider : ITrackDemandProfileProvider
    {
        public TrackDemandProfile GetProfile(RaceWeekendContext weekend) =>
            DriverModel.DriverSimulationTestData.CreateTrackProfile();
    }

    private sealed class FixedSeriesSlugResolver : ISeriesSlugResolver
    {
        public Task<string?> ResolveSlugAsync(int seriesId, CancellationToken ct = default) =>
            Task.FromResult<string?>("f1");
    }

    private sealed class FixedSeriesSimulationProfileProvider : ISeriesSimulationProfileProvider
    {
        public SeriesSimulationProfile GetProfile(string? seriesSlug) =>
            DriverModel.DriverSimulationTestData.CreateSeriesProfile();
    }

    private sealed class NeverUsedDriverPerformanceProfileFactory : IDriverPerformanceProfileFactory
    {
        public DriverSimulationFoundation Create(
            Guid gameId,
            RaceWeekendContext weekend,
            string seriesSlug,
            TrackDemandProfile trackProfile,
            SeriesSimulationProfile seriesProfile,
            EntryDriverInfo driver,
            int? teamId,
            string teamName,
            CarSnapshot snapshot) =>
            throw new InvalidOperationException("Driver profile factory should not be used when the weekend has no entrants.");
    }

    private sealed class NoOpCarRepository : ICarRepository
    {
        public Task<IReadOnlyList<PartSpec>> GetPartsForTeamAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>([]);

        public Task<IReadOnlyList<PartSpec>> GetPartHistoryForTeamAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>([]);

        public Task<IReadOnlyList<PartSpec>> GetAllPartsAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>([]);

        public Task AddPartAsync(Guid gameId, PartSpec part, CancellationToken ct = default) =>
            throw new InvalidOperationException();

        public Task UpdatePartAsync(Guid gameId, PartSpec part, CancellationToken ct = default) =>
            throw new InvalidOperationException();

        public Task<IReadOnlyList<DevelopmentProject>> GetProjectsForTeamAsync(
            Guid gameId,
            int teamId,
            ProjectStatus? statusFilter = null,
            CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DevelopmentProject>>([]);

        public Task<IReadOnlyList<DevelopmentProject>> GetAllActiveProjectsAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DevelopmentProject>>([]);

        public Task<DevelopmentProject?> GetProjectByIdAsync(Guid gameId, Guid projectId, CancellationToken ct = default) =>
            Task.FromResult<DevelopmentProject?>(null);

        public Task AddProjectAsync(Guid gameId, DevelopmentProject project, CancellationToken ct = default) =>
            throw new InvalidOperationException();

        public Task UpdateProjectAsync(Guid gameId, DevelopmentProject project, CancellationToken ct = default) =>
            throw new InvalidOperationException();
    }

    private sealed class NoOpDriverStep8StateRepository : IDriverStep8StateRepository
    {
        public Task<PersistedDriverObservabilitySnapshot?> GetObservabilityStateAsync(Guid gameId, int observerOrganizationId, long driverPageId, CancellationToken ct = default) =>
            Task.FromResult<PersistedDriverObservabilitySnapshot?>(null);

        public Task<IReadOnlyList<PersistedDriverObservabilitySnapshot>> GetObservabilityStatesAsync(Guid gameId, int observerOrganizationId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PersistedDriverObservabilitySnapshot>>([]);

        public Task UpsertObservabilityStateAsync(Guid gameId, PersistedDriverObservabilitySnapshot snapshot, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot>> GetDynamicStatesAsync(Guid gameId, IReadOnlyCollection<long> driverPageIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot>>(new Dictionary<long, PersistedDriverDynamicStateSnapshot>());

        public Task UpsertDynamicStatesAsync(Guid gameId, IReadOnlyCollection<PersistedDriverDynamicStateSnapshot> snapshots, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
