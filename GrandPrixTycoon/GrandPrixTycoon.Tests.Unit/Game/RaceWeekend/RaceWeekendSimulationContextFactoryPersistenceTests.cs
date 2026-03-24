using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend;

public sealed class RaceWeekendSimulationContextFactoryPersistenceTests
{
    [Fact]
    public async Task CreateAsync_RehydratesPersistedDynamicState_WithoutPersistingTransientRelationshipOrFamiliarityState()
    {
        var gameId = Guid.Parse("66666666-6666-6666-6666-666666666666");
        var persistedDynamicState = new DriverDynamicState(
            new ConfidenceState(77d, 6d, 72d, 4d),
            new MoraleState(70d, 4d, 69d, 66d),
            new PressureState(36d, 3d, 2d),
            new FormState(74d, 5d),
            new AvailabilityState(18d, 14d));
        var factory = new RaceWeekendSimulationContextFactory(
            new NoOpCarRepository(),
            new FixedDriverStep8StateRepository(
                new PersistedDriverDynamicStateSnapshot(
                    44,
                    persistedDynamicState,
                    DriverStep8PersistenceSchemaVersions.DynamicState,
                    new DateTimeOffset(2026, 7, 5, 18, 0, 0, TimeSpan.Zero))),
            new FixedTrackDemandProfileProvider(),
            new FixedDriverPerformanceProfileFactory(),
            new FixedSeriesSlugResolver(),
            new FixedSeriesSimulationProfileProvider(),
            new FixedWeekendWeatherTruthResolver());

        var context = await factory.CreateAsync(
            gameId,
            DriverModel.DriverSimulationTestData.CreateWeekend(
                DriverModel.DriverSimulationTestData.CreateEntry(
                    entryId: 12,
                    teamId: 12,
                    teamName: "Test Team",
                    DriverModel.DriverSimulationTestData.CreateDriverInfo(44, "Persisted Driver"))));

        var entrant = Assert.Single(context.Entrants);
        Assert.Equal(persistedDynamicState, entrant.DriverFoundation.Driver.DynamicState);
        Assert.Equal(61d, entrant.DriverFoundation.Driver.FamiliarityState.CarFamiliarityState.CarFamiliarity);
        Assert.Contains(
            entrant.DriverFoundation.Driver.RelationshipState.Relationships.Keys,
            key => key.TargetRole == RelationshipTargetRole.RaceEngineer);
    }

    private sealed class FixedDriverStep8StateRepository : IDriverStep8StateRepository
    {
        private readonly IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot> _dynamicStates;

        public FixedDriverStep8StateRepository(params PersistedDriverDynamicStateSnapshot[] dynamicStates)
        {
            _dynamicStates = dynamicStates.ToDictionary(snapshot => snapshot.DriverPageId);
        }

        public Task<PersistedDriverObservabilitySnapshot?> GetObservabilityStateAsync(Guid gameId, int observerOrganizationId, long driverPageId, CancellationToken ct = default) =>
            Task.FromResult<PersistedDriverObservabilitySnapshot?>(null);

        public Task<IReadOnlyList<PersistedDriverObservabilitySnapshot>> GetObservabilityStatesAsync(Guid gameId, int observerOrganizationId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PersistedDriverObservabilitySnapshot>>([]);

        public Task UpsertObservabilityStateAsync(Guid gameId, PersistedDriverObservabilitySnapshot snapshot, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot>> GetDynamicStatesAsync(Guid gameId, IReadOnlyCollection<long> driverPageIds, CancellationToken ct = default)
        {
            IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot> snapshots = _dynamicStates
                .Where(pair => driverPageIds.Contains(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value);
            return Task.FromResult(snapshots);
        }

        public Task UpsertDynamicStatesAsync(Guid gameId, IReadOnlyCollection<PersistedDriverDynamicStateSnapshot> snapshots, CancellationToken ct = default) =>
            Task.CompletedTask;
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

    private sealed class FixedWeekendWeatherTruthResolver : IWeekendWeatherTruthResolver
    {
        public WeekendWeatherTruth Resolve(Guid gameId, RaceWeekendContext weekend, string seriesSlug) =>
            new(
                43210,
                new Dictionary<Domain.ChampionshipRules.SessionType, SessionWeatherTruth>
                {
                    [Domain.ChampionshipRules.SessionType.Qualifying] = new(SurfaceStateClass.Dry, 0d, 0d, 1d),
                    [Domain.ChampionshipRules.SessionType.FeatureRace] = new(SurfaceStateClass.Dry, 0d, 0d, 1d)
                });
    }

    private sealed class FixedDriverPerformanceProfileFactory : IDriverPerformanceProfileFactory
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
            DriverModel.DriverSimulationTestData.CreateFoundation(
                driver.PageId ?? 44,
                driver.DriverName,
                teamId ?? 12,
                teamName);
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

        public Task<IReadOnlyList<DevelopmentProject>> GetProjectsForTeamAsync(Guid gameId, int teamId, ProjectStatus? statusFilter = null, CancellationToken ct = default) =>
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
}
