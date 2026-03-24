using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.RaceWeekend;
using GrandPrixTycoon.Domain.Simulation.Drivers;
using GrandPrixTycoon.Infrastructure.Drivers;
using GrandPrixTycoon.Tests.Support;

namespace GrandPrixTycoon.Tests.Integration.RaceWeekend;

public sealed class DriverWeekendObservabilityIntegrationTests
{
    [Fact]
    public void AuthoritativeStep8Run_CanFeedObservabilityDebrief_WithoutChangingPublicBridgeContracts()
    {
        var store = new Step8BridgeArtifactStore();
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline());
        var resolver = new AdvancedRaceWeekendResolver(bridge, store);
        var service = new DriverWeekendObservabilityService(store);
        var entrants = new[]
        {
            CreateEntrant(driverPageId: 44, driverName: "Player One", teamId: 12, teamName: "Test Team"),
            CreateEntrant(driverPageId: 45, driverName: "Player Two", teamId: 12, teamName: "Test Team"),
            CreateEntrant(driverPageId: 46, driverName: "Rival", teamId: 13, teamName: "Rival Team")
        };
        var weatherTruth = new WeekendWeatherTruth(
            24681,
            new Dictionary<SessionType, SessionWeatherTruth>
            {
                [SessionType.Qualifying] = new(SurfaceStateClass.Dry, 0d, 0d, 1d),
                [SessionType.FeatureRace] = new(SurfaceStateClass.Wet, 0.66d, 0.14d, 0.78d)
            });
        var context = CreateContext(entrants, weatherTruth);
        var raw = resolver.Resolve(context);
        var official = BuildOfficialWeekendResult(raw, context);

        var debrief = service.BuildWeekendDebrief(
            context.GameId,
            official,
            context.Weekend.RaceDate,
            context.Weekend.TrackId,
            observerOrganizationId: 12);

        Assert.NotNull(debrief);
        Assert.NotEmpty(debrief!.Drivers);
        Assert.Contains(debrief.Drivers, driver => driver.Reports.Any(report => report.ReportType == DriverReportType.SessionDebrief));
        Assert.Equal(["Entrants", "SeriesProfile", "SeriesSlug", "TrackProfile"], typeof(SimulationBridgeResult).GetProperties().Select(property => property.Name).OrderBy(name => name).ToArray());
    }

    [Fact]
    public async Task AuthoritativeStep8Run_CanFeedInsightDelivery_ThroughInboxAndTeamSurface()
    {
        var store = new Step8BridgeArtifactStore();
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline());
        var resolver = new AdvancedRaceWeekendResolver(bridge, store);
        var observabilityService = new DriverWeekendObservabilityService(store);
        var gameId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteDriverStep8StateRepository(fixture.Database);
        var firstInbox = new FakeInboxService();
        var entrants = new[]
        {
            CreateEntrant(driverPageId: 44, driverName: "Player One", teamId: 12, teamName: "Test Team"),
            CreateEntrant(driverPageId: 45, driverName: "Player Two", teamId: 12, teamName: "Test Team"),
            CreateEntrant(driverPageId: 46, driverName: "Rival", teamId: 13, teamName: "Rival Team")
        };
        var weatherTruth = new WeekendWeatherTruth(
            24681,
            new Dictionary<SessionType, SessionWeatherTruth>
            {
                [SessionType.Qualifying] = new(SurfaceStateClass.Dry, 0d, 0d, 1d),
                [SessionType.FeatureRace] = new(SurfaceStateClass.Wet, 0.66d, 0.14d, 0.78d)
            });
        var context = CreateContext(entrants, weatherTruth);
        var raw = resolver.Resolve(context);
        var official = BuildOfficialWeekendResult(raw, context);
        var debrief = observabilityService.BuildWeekendDebrief(
            context.GameId,
            official,
            context.Weekend.RaceDate,
            context.Weekend.TrackId,
            observerOrganizationId: 12);

        var firstService = new DriverInsightService(
            new DriverInsightRuntimeStore(),
            new FakeGameSessionService(gameId, teamId: 12),
            firstInbox,
            repository);
        var publishedDebrief = await firstService.PublishWeekendInsightsAsync(gameId, 12, debrief);

        var secondInbox = new FakeInboxService();
        var reloadedService = new DriverInsightService(
            new DriverInsightRuntimeStore(),
            new FakeGameSessionService(gameId, teamId: 12),
            secondInbox,
            repository);
        var reloadedDebrief = await reloadedService.PublishWeekendInsightsAsync(gameId, 12, debrief);
        var teamInsights = await reloadedService.GetTeamInsightsAsync(gameId);

        Assert.NotNull(publishedDebrief);
        Assert.NotNull(reloadedDebrief);
        Assert.Equal(2, teamInsights.Drivers.Count);
        Assert.NotEmpty(firstInbox.Items);
        Assert.Empty(secondInbox.Items);
        Assert.All(teamInsights.Drivers, driver => Assert.False(string.IsNullOrWhiteSpace(driver.LatestHeadline)));
        Assert.All(reloadedDebrief!.Drivers.Where(driver => driver.TeamId == 12), driver =>
            Assert.All(driver.ObservabilityState.ReportState.LatestInsights, insight => Assert.False(insight.IsNew)));
        Assert.Equal(["Entrants", "SeriesProfile", "SeriesSlug", "TrackProfile"], typeof(SimulationBridgeResult).GetProperties().Select(property => property.Name).OrderBy(name => name).ToArray());
    }

    private static OfficialWeekendResult BuildOfficialWeekendResult(
        RawWeekendOutcome raw,
        RaceWeekendSimulationContext context)
    {
        var sessions = raw.Sessions
            .Select(session => new OfficialSessionResult(
                session.SessionType,
                session.SessionName,
                session.Kind,
                AwardsChampionshipPoints: session.Kind == WeekendSessionResultKind.Classification,
                ScoringProfileKey: session.Kind == WeekendSessionResultKind.Classification ? "test" : null,
                session.Grid.Select(entry => new QualifyingEntry(
                    entry.DriverPageId,
                    entry.DriverName,
                    entry.TeamId,
                    entry.TeamName,
                    entry.GridPosition)).ToList(),
                session.Classification.Select(entry => new RaceClassificationEntry(
                    entry.DriverPageId,
                    entry.DriverName,
                    entry.TeamId,
                    entry.TeamName,
                    entry.FinishPosition,
                    0m,
                    entry.IsClassified)).ToList()))
            .ToList();

        return new OfficialWeekendResult(
            raw.Round,
            raw.RaceId,
            raw.RaceName,
            raw.Resolver,
            context.SeriesSlug,
            "test-rules",
            "test-weekend",
            sessions,
            new OfficialRoundResult(
                SeasonId: 2026,
                Round: raw.Round,
                RaceId: raw.RaceId,
                RaceName: raw.RaceName,
                SeriesSlug: context.SeriesSlug,
                RulesProfileKey: "test-rules",
                WeekendFormatKey: "test-weekend",
                TeamPointsPolicy: TeamPointsPolicy.SumAllDrivers,
                Status: OfficialRoundResultStatus.Official,
                ResultVersion: 1,
                Source: "IntegrationTest",
                SessionResults: [],
                DriverResults: [],
                TeamResults: []));
    }

    private static RaceWeekendSimulationContext CreateContext(
        SimulationEntrant[] entrants,
        WeekendWeatherTruth weekendWeatherTruth) =>
        new(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            new RaceWeekendContext(
                SeriesId: 1,
                Round: 1,
                RaceId: 100,
                TrackId: 14,
                RaceName: "British Grand Prix",
                TrackName: "Silverstone",
                Country: "United Kingdom",
                Locality: "Silverstone",
                RaceDate: new DateOnly(2026, 7, 5),
                Entries: []),
            "f1",
            new TrackDemandProfile(
                "Integration Track",
                [
                    new MinisectorDefinition(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.4d, 0.08d, 0.05d, 0.04d),
                    new MinisectorDefinition(MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.3d, 0.07d, 0.04d, 0.02d),
                    new MinisectorDefinition(MinisectorPhase.Straight, MinisectorSpeedClass.High, 0.3d, 0.03d, 0.05d, 0.10d)
                ],
                [new TrackDemandSummary("Balanced", 1.0d)]),
            new SeriesSimulationProfile(
                "f1",
                IsSpecSeries: false,
                UsesEnergyDeployment: true,
                HardwareDifferentiationFactor: 1.0,
                SetupInfluence: 0.7,
                TireInfluence: 0.8,
                ReliabilityInfluence: 0.9,
                SpecPerformanceCompression: 1.0,
                DeratingRiskScale: 1.0,
                FailureRiskScale: 1.0),
            entrants,
            BaseSeed: 12345,
            weekendWeatherTruth);

    private static SimulationEntrant CreateEntrant(
        long driverPageId,
        string driverName,
        int teamId,
        string teamName)
    {
        var profileTruth = new DriverProfileTruth(
            new DriverPaceProfile(68d, 66d, 67d, 69d),
            new DriverExecutionDescriptorProfile(64d, 63d, 62d),
            new DriverMentalDescriptorProfile(65d, 64d, 61d, 63d),
            new DriverSensitivityProfile(0.40d, 0.42d, 0.41d, 0.50d, 0.50d, 0.55d, 0.45d));
        var foundation = new DriverSimulationFoundation(
            new DriverModelRoot(
                new DriverIdentity(driverPageId, driverName, teamId, teamName),
                profileTruth,
                new DriverDynamicState(
                    new ConfidenceState(56d, 0d, 50d, 0d),
                    new MoraleState(55d, 0d, 55d, 55d),
                    new PressureState(44d, 0d, 0d),
                    new FormState(50d, 0d),
                    new AvailabilityState(10d, 10d)),
                new DriverFamiliarityState(
                    new CarFamiliarityState(61d, 60d, 58d),
                    new TeamFamiliarityState(60d, 58d, 58d),
                    new TrackFamiliarityState(14, 57d, 57d)),
                new DriverRelationshipState(new Dictionary<RelationshipTargetKey, DirectionalRelationshipRecord>
                {
                    [new RelationshipTargetKey($"{teamId}:engineer", RelationshipTargetRole.RaceEngineer, "integration")] =
                        new(55d, 55d, 55d, 55d, 0d, 55d, 55d)
                })),
            DriverSimulationPlaceholderDefaults.BuildBeliefStateFromTruth(profileTruth),
            DriverSimulationPlaceholderDefaults.BuildNeutralTireState("test-compound"),
            new DriverExternalContextRefs(
                DriverSimulationPlaceholderDefaults.BuildNeutralTireCompound("test-compound"),
                DriverSimulationPlaceholderDefaults.BuildNeutralVehiclePerformanceState(),
                DriverSimulationPlaceholderDefaults.BuildNeutralSetupBalanceState(),
                DriverSimulationPlaceholderDefaults.BuildNeutralWeatherTrackState(),
                DriverSimulationPlaceholderDefaults.BuildNeutralSessionContext("Integration", 14, "Silverstone"),
                DriverSimulationPlaceholderDefaults.BuildNeutralDrivingIntent()));

        return new SimulationEntrant(
            driverPageId,
            driverName,
            teamId,
            teamName,
            EntryId: teamId,
            CreateSnapshot(teamId),
            foundation);
    }

    private static CarSnapshot CreateSnapshot(int teamId) =>
        new(
            TeamId: teamId,
            Attributes: new Dictionary<GrandPrixTycoon.Domain.Management.Car.CarAttribute, int>
            {
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.EntryStability] = 72,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.TurnInResponse] = 70,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.MediumSpeedCornering] = 71,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.HighSpeedCornering] = 73,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.HighSpeedStability] = 72,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.Traction] = 69,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.PowerOutput] = 74,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.DragEfficiency] = 73,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.SetupWindow] = 71,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.TireManagement] = 70,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.Reliability] = 74,
                [GrandPrixTycoon.Domain.Management.Car.CarAttribute.EnergyDeployment] = 72
            },
            OverallRating: 72,
            ReliabilityRating: 74,
            InstalledParts: []);

    private sealed record InboxItem(string Title, string Body);

    private sealed class FakeInboxService : IInboxService
    {
        public List<InboxItem> Items { get; } = [];

        public Task<InboxIndexVm> GetInboxAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult(new InboxIndexVm([], 0));

        public Task<int> GetUnreadCountAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task MarkReadAsync(Guid gameId, Guid itemId, CancellationToken ct = default) => Task.CompletedTask;
        public Task MarkAllReadAsync(Guid gameId, CancellationToken ct = default) => Task.CompletedTask;

        public Task AddItemAsync(Guid gameId, int teamId, string title, string body, string severity, string? deepLinkSegment = null, CancellationToken ct = default)
        {
            Items.Add(new InboxItem(title, body));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeGameSessionService : IGameSessionService
    {
        private readonly GameSession _session;

        public FakeGameSessionService(Guid gameId, int teamId)
        {
            _session = new GameSession(
                gameId,
                "Integration Test Save",
                1,
                "F1",
                teamId,
                "Test Team",
                new DateOnly(2026, 7, 5),
                2026,
                GameStatus.Active,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow);
        }

        public Task<GameSession?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<GameSession?>(id == _session.Id ? _session : null);

        public Task<IReadOnlyList<GameSessionSummary>> GetAllAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<GameSession> CreateAsync(CreateGameRequest request, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task UpdateAsync(GameSession session, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task DeleteAsync(Guid id, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SeriesSelectionItem>> GetAvailableSeriesAsync(CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<TeamSelectionItem>> GetTeamsForSeriesAsync(int seriesId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
