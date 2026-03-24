using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.Drivers;

public sealed class DriverInsightServiceTests
{
    [Fact]
    public async Task PublishWeekendInsightsAsync_NewReportsSurfaceOnce_AndDuplicateInboxSpamIsPrevented()
    {
        var gameId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var inbox = new FakeInboxService();
        var sessionService = new FakeGameSessionService(gameId, teamId: 12);
        var runtimeStore = new DriverInsightRuntimeStore();
        var service = new DriverInsightService(runtimeStore, sessionService, inbox);
        var debrief = CreateDebrief();

        var firstPublish = await service.PublishWeekendInsightsAsync(gameId, 12, debrief);
        var secondPublish = await service.PublishWeekendInsightsAsync(gameId, 12, debrief);

        Assert.NotNull(firstPublish);
        Assert.NotNull(secondPublish);
        Assert.Equal(2, inbox.Items.Count);
        Assert.Equal(
            ["Test Driver: Pressure Read", "Test Driver: Wet Read"],
            inbox.Items.Select(item => item.Title).ToArray());
        Assert.Contains(firstPublish!.Drivers[0].ObservabilityState.ReportState.LatestInsights, insight => insight.IsNew);
        Assert.All(secondPublish!.Drivers[0].ObservabilityState.ReportState.LatestInsights, insight => Assert.False(insight.IsNew));
        Assert.Equal(8, secondPublish.Drivers[0].ObservabilityState.ReportState.DeliveryRecords.Count);
    }

    [Fact]
    public async Task GetTeamInsightsAsync_MapsRuntimeEntriesIntoTeamSurfaceViewModel()
    {
        var gameId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var inbox = new FakeInboxService();
        var sessionService = new FakeGameSessionService(gameId, teamId: 12);
        var runtimeStore = new DriverInsightRuntimeStore();
        var service = new DriverInsightService(runtimeStore, sessionService, inbox);

        await service.PublishWeekendInsightsAsync(gameId, 12, CreateDebrief());
        var teamInsights = await service.GetTeamInsightsAsync(gameId);
        var driver = Assert.Single(teamInsights.Drivers);

        Assert.Equal("Test Driver", driver.DriverName);
        Assert.Equal("Pressure Read", driver.LatestTitle);
        Assert.NotEmpty(driver.InsightChips);
        Assert.Contains("Battles", driver.SourceBadges);
        Assert.True(driver.HasNewInsights);
    }

    private static WeekendDriverDebrief CreateDebrief()
    {
        var estimate = new BeliefEstimate(
            EstimatedValue: 0.70d,
            Confidence: 0.62d,
            Freshness: 0.80d,
            Breadth: 0.52d,
            EvidenceWeight: 1.0d,
            LastMeaningfulUpdateTimestamp: new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero),
            PrimarySources: [DriverObservationSourceType.RacecraftEvent, DriverObservationSourceType.WetSession],
            LockedForDisplay: true);

        var reportState = new DriverReportingState(
            LastDeliveredReportHashes: [],
            LastKnownNarrativeSummaries: new Dictionary<DriverReportTopic, string>(),
            ActiveWarnings: [DriverReportWarningFlag.MixedSignals],
            UnreadInsightFlags: [DriverInsightFlag.PressureReadUnlocked, DriverInsightFlag.WetReadUnlocked],
            DeliveryRecords: [],
            LatestInsights:
            [
                new DriverLatestInsightSummary(
                    DriverReportType.PressureRead,
                    DriverReportTopic.PressureRead,
                    "Pressure Read",
                    "Current evidence, led by battle samples and wet running, consistently backs a strong pressure handling impression.",
                    "hash-pressure",
                    DriverInsightSeverity.Warning,
                    95,
                    IsNew: false,
                    [DriverObservationSourceType.RacecraftEvent, DriverObservationSourceType.WetSession],
                    [DriverInsightFlag.PressureReadUnlocked],
                    [DriverReportWarningFlag.MixedSignals]),
                new DriverLatestInsightSummary(
                    DriverReportType.WetRead,
                    DriverReportTopic.WetRead,
                    "Wet Read",
                    "Wet running remains too limited for anything stronger than a tentative read.",
                    "hash-wet",
                    DriverInsightSeverity.Warning,
                    90,
                    IsNew: false,
                    [DriverObservationSourceType.WetSession],
                    [DriverInsightFlag.WetReadUnlocked],
                    [DriverReportWarningFlag.NoWetData]),
                new DriverLatestInsightSummary(
                    DriverReportType.SessionDebrief,
                    DriverReportTopic.PaceOverview,
                    "Session Debrief",
                    "Current evidence, led by qualifying and race running, supports a balanced session delivery read without a sharp edge either way.",
                    "hash-session",
                    DriverInsightSeverity.Info,
                    76,
                    IsNew: false,
                    [DriverObservationSourceType.Qualifying, DriverObservationSourceType.RaceSession],
                    [DriverInsightFlag.PaceReadUnlocked],
                    [])
            ]);

        var state = new DriverObservabilityState(
            DriverPageId: 44,
            ObserverOrganizationId: 12,
            KnowledgeVersion: 1,
            LastGlobalBeliefUpdateTimestamp: new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero),
            LastReportGenerationTimestamp: new DateTimeOffset(2026, 3, 24, 12, 0, 0, TimeSpan.Zero),
            BeliefState: new DriverObservabilityBeliefState(
                new DriverProfileBeliefBlock(estimate, estimate),
                new DriverBehaviorBeliefBlock(estimate, estimate, estimate),
                new DriverMentalBeliefBlock(estimate, estimate, estimate),
                new DriverRelationshipBeliefBlock(estimate, estimate),
                new DriverContextBeliefBlock(estimate, estimate),
                OverallKnowledgeRating: 0.64d),
            EvidenceLog: new DriverEvidenceLedger(
                Items: [],
                AggregateCounters: new DriverEvidenceAggregateCounters(0, 0, 0, 0, 0, 0, 0, 0),
                LastDecayPassTimestamp: null,
                LastAggregationPassTimestamp: null),
            ReportState: reportState,
            VisibilityFlags: new DriverVisibilityFlags(true, true, true, true, true, true, true, true, true));

        return new WeekendDriverDebrief(
            Round: 7,
            RaceId: 101,
            RaceName: "Test Grand Prix",
            Drivers:
            [
                new WeekendDriverDebriefEntry(
                    DriverPageId: 44,
                    DriverName: "Test Driver",
                    TeamId: 12,
                    TeamName: "Test Team",
                    ObservabilityState: state,
                    Reports: [])
            ]);
    }

    private sealed record InboxItem(string Title, string Body, string Severity, string? DeepLinkSegment);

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
            Items.Add(new InboxItem(title, body, severity, deepLinkSegment));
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
                "Unit Test Save",
                1,
                "F1",
                teamId,
                "Test Team",
                new DateOnly(2026, 3, 24),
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
