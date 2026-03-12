using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.RaceWeekend;
using GrandPrixTycoon.Domain.Racing;

return await TestRunner.RunAsync();

internal static class TestRunner
{
    public static async Task<int> RunAsync()
    {
        var tests = new (string Name, Func<Task> Run)[]
        {
            ("Bridge prefers low-speed car on Monaco", BridgePrefersLowSpeedCarOnMonacoAsync),
            ("Bridge prefers power car on Monza", BridgePrefersPowerCarOnPowerTrackAsync),
            ("Track profile provider falls back to generic profile", TrackProfileProviderFallsBackAsync),
            ("Advanced resolver is deterministic", AdvancedResolverIsDeterministicAsync),
            ("RaceWeekendService simulate path scores results", RaceWeekendServiceSimulateScoresAsync)
        };

        foreach (var (name, run) in tests)
        {
            try
            {
                await run().ConfigureAwait(false);
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[FAIL] {name}");
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }

        return 0;
    }

    private static Task BridgePrefersLowSpeedCarOnMonacoAsync()
    {
        var bridge = new RaceWeekendSimulationBridge();
        var context = BuildContext(
            raceId: 1,
            raceName: "Monaco Grand Prix",
            trackName: "Monaco",
            [
                BuildEntrant(1, "Low Speed Hero", 10, "Team A", LowSpeedSnapshot(10)),
                BuildEntrant(2, "Power Runner", 20, "Team B", PowerSnapshot(20))
            ]);

        var result = bridge.Build(context);
        var lowSpeed = result.Entrants.Single(x => x.Entrant.DriverName == "Low Speed Hero");
        var power = result.Entrants.Single(x => x.Entrant.DriverName == "Power Runner");

        Assert(lowSpeed.QualifyingBaseScore > power.QualifyingBaseScore,
            "Expected the low-speed car to outperform the power car on a Monaco-style profile.");

        return Task.CompletedTask;
    }

    private static Task BridgePrefersPowerCarOnPowerTrackAsync()
    {
        var bridge = new RaceWeekendSimulationBridge();
        var context = BuildContext(
            raceId: 2,
            raceName: "Italian Grand Prix",
            trackName: "Monza",
            [
                BuildEntrant(1, "Low Speed Hero", 10, "Team A", LowSpeedSnapshot(10)),
                BuildEntrant(2, "Power Runner", 20, "Team B", PowerSnapshot(20))
            ]);

        var result = bridge.Build(context);
        var lowSpeed = result.Entrants.Single(x => x.Entrant.DriverName == "Low Speed Hero");
        var power = result.Entrants.Single(x => x.Entrant.DriverName == "Power Runner");

        Assert(power.QualifyingBaseScore > lowSpeed.QualifyingBaseScore,
            "Expected the power car to outperform the low-speed car on a Monza-style profile.");

        return Task.CompletedTask;
    }

    private static Task TrackProfileProviderFallsBackAsync()
    {
        var provider = new TrackDemandProfileProvider();
        var profile = provider.GetProfile(new RaceWeekendContext(
            Round: 1,
            RaceId: 9999,
            RaceName: "Unknown Trophy",
            TrackName: "Somewhere Park",
            Country: "Nowhere",
            Locality: "Nowhere",
            RaceDate: new DateOnly(2026, 1, 1),
            Entries: []));

        Assert(profile.ProfileName == "Generic Balanced",
            $"Expected generic fallback profile, got '{profile.ProfileName}'.");
        Assert(profile.Minisectors.Count > 0, "Expected fallback profile to include minisectors.");

        return Task.CompletedTask;
    }

    private static Task AdvancedResolverIsDeterministicAsync()
    {
        var resolver = new AdvancedRaceWeekendResolver(new RaceWeekendSimulationBridge());
        var context = BuildContext(
            raceId: 3,
            raceName: "British Grand Prix",
            trackName: "Silverstone",
            [
                BuildEntrant(1, "Driver One", 10, "Team A", BalancedSnapshot(10)),
                BuildEntrant(2, "Driver Two", 20, "Team B", PowerSnapshot(20)),
                BuildEntrant(3, "Driver Three", 30, "Team C", LowSpeedSnapshot(30))
            ]);

        var first = resolver.Resolve(context);
        var second = resolver.Resolve(context);

        Assert(first == second, "Expected resolver output to be deterministic for the same simulation context.");

        return Task.CompletedTask;
    }

    private static async Task RaceWeekendServiceSimulateScoresAsync()
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Test Save",
            seriesId: 1,
            seriesName: "Formula Test",
            teamId: 10,
            teamName: "Team A",
            currentDate: new DateOnly(2026, 5, 1),
            currentSeasonId: 2026,
            status: GameStatus.Active,
            createdAt: DateTimeOffset.UtcNow,
            lastPlayedAt: DateTimeOffset.UtcNow,
            phase: SeasonPhase.InSeason,
            currentRound: 0);

        var weekend = new RaceWeekendContext(
            Round: 1,
            RaceId: 101,
            RaceName: "British Grand Prix",
            TrackName: "Silverstone",
            Country: "United Kingdom",
            Locality: "Silverstone",
            RaceDate: new DateOnly(2026, 5, 10),
            Entries:
            [
                new EntryWithDrivers(1, "11", 10, "Team A", [new EntryDriverInfo(1, "Driver One", null)]),
                new EntryWithDrivers(2, "22", 20, "Team B", [new EntryDriverInfo(2, "Driver Two", null)])
            ]);

        var simulationContext = BuildContext(
            raceId: 101,
            raceName: "British Grand Prix",
            trackName: "Silverstone",
            [
                BuildEntrant(1, "Driver One", 10, "Team A", BalancedSnapshot(10)),
                BuildEntrant(2, "Driver Two", 20, "Team B", PowerSnapshot(20))
            ],
            round: 1,
            baseWeekend: weekend);

        var service = new RaceWeekendService(
            new StubGameSessionService(session),
            new StubSeasonCalendarProvider([new CalendarItem(101, 1, "British Grand Prix", null, "Silverstone", "United Kingdom", "Silverstone", new DateOnly(2026, 5, 10))]),
            new StubSeasonDetailsService(weekend.Entries),
            new StubSimulationContextFactory(simulationContext),
            new AdvancedRaceWeekendResolver(new RaceWeekendSimulationBridge()),
            new StubChampionshipService(),
            new StubRulesResolver(),
            new ResultScorer(),
            new StubSeasonCatalog(new Season(2026, 1, "Formula Test", 2026)),
            new StubFinanceService());

        var result = await service.SimulateAsync(gameId, 1).ConfigureAwait(false);

        Assert(result.Race.Results.Count == 2, "Expected two race results.");
        Assert(result.Race.Results[0].PointsAwarded > 0m, "Expected the race winner to receive points.");
        Assert(result.Race.Results[1].PointsAwarded == 0m, "Expected second place to score zero in the two-point test profile.");
    }

    private static RaceWeekendSimulationContext BuildContext(
        int raceId,
        string raceName,
        string trackName,
        IReadOnlyList<SimulationEntrant> entrants,
        int round = 1,
        RaceWeekendContext? baseWeekend = null)
    {
        var weekend = baseWeekend ?? new RaceWeekendContext(
            Round: round,
            RaceId: raceId,
            RaceName: raceName,
            TrackName: trackName,
            Country: "Country",
            Locality: "Locality",
            RaceDate: new DateOnly(2026, 1, 1),
            Entries: []);

        return new RaceWeekendSimulationContext(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            weekend,
            new TrackDemandProfileProvider().GetProfile(weekend),
            entrants,
            StableRandom.Seed("test", raceId, raceName, trackName, round));
    }

    private static SimulationEntrant BuildEntrant(
        long driverPageId,
        string driverName,
        int teamId,
        string teamName,
        CarSnapshot snapshot)
    {
        return new SimulationEntrant(
            driverPageId,
            driverName,
            teamId,
            teamName,
            teamId,
            snapshot,
            new DriverPerformanceProfile(65, 65, 65, 65, 65));
    }

    private static CarSnapshot LowSpeedSnapshot(int teamId) => BuildSnapshot(teamId, new Dictionary<CarAttribute, int>
    {
        [CarAttribute.EntryStability] = 78,
        [CarAttribute.TurnInResponse] = 82,
        [CarAttribute.LowSpeedCornering] = 88,
        [CarAttribute.MediumSpeedCornering] = 66,
        [CarAttribute.HighSpeedCornering] = 54,
        [CarAttribute.HighSpeedStability] = 52,
        [CarAttribute.Traction] = 86,
        [CarAttribute.PowerOutput] = 48,
        [CarAttribute.DragEfficiency] = 44,
        [CarAttribute.SetupWindow] = 72,
        [CarAttribute.TireManagement] = 68,
        [CarAttribute.Reliability] = 63,
        [CarAttribute.EnergyDeployment] = 50
    });

    private static CarSnapshot PowerSnapshot(int teamId) => BuildSnapshot(teamId, new Dictionary<CarAttribute, int>
    {
        [CarAttribute.EntryStability] = 58,
        [CarAttribute.TurnInResponse] = 56,
        [CarAttribute.LowSpeedCornering] = 50,
        [CarAttribute.MediumSpeedCornering] = 63,
        [CarAttribute.HighSpeedCornering] = 76,
        [CarAttribute.HighSpeedStability] = 80,
        [CarAttribute.Traction] = 58,
        [CarAttribute.PowerOutput] = 92,
        [CarAttribute.DragEfficiency] = 88,
        [CarAttribute.SetupWindow] = 64,
        [CarAttribute.TireManagement] = 62,
        [CarAttribute.Reliability] = 67,
        [CarAttribute.EnergyDeployment] = 82
    });

    private static CarSnapshot BalancedSnapshot(int teamId) => BuildSnapshot(teamId, new Dictionary<CarAttribute, int>
    {
        [CarAttribute.EntryStability] = 70,
        [CarAttribute.TurnInResponse] = 70,
        [CarAttribute.LowSpeedCornering] = 70,
        [CarAttribute.MediumSpeedCornering] = 70,
        [CarAttribute.HighSpeedCornering] = 70,
        [CarAttribute.HighSpeedStability] = 70,
        [CarAttribute.Traction] = 70,
        [CarAttribute.PowerOutput] = 70,
        [CarAttribute.DragEfficiency] = 70,
        [CarAttribute.SetupWindow] = 70,
        [CarAttribute.TireManagement] = 70,
        [CarAttribute.Reliability] = 70,
        [CarAttribute.EnergyDeployment] = 70
    });

    private static CarSnapshot BuildSnapshot(int teamId, IReadOnlyDictionary<CarAttribute, int> values)
    {
        var attributes = Enum
            .GetValues<CarAttribute>()
            .ToDictionary(attr => attr, attr => values.TryGetValue(attr, out var value) ? value : 50);

        return new CarSnapshot(
            teamId,
            attributes,
            (int)Math.Round(attributes.Values.Average()),
            attributes[CarAttribute.Reliability],
            []);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class StubGameSessionService : IGameSessionService
    {
        private readonly GameSession _session;

        public StubGameSessionService(GameSession session) => _session = session;

        public Task<GameSession?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult<GameSession?>(_session);

        public Task<IReadOnlyList<GameSessionSummary>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<GameSessionSummary>>([]);

        public Task<GameSession> CreateAsync(CreateGameRequest request, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task UpdateAsync(GameSession session, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<SeriesSelectionItem>> GetAvailableSeriesAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<SeriesSelectionItem>>([]);

        public Task<IReadOnlyList<TeamSelectionItem>> GetTeamsForSeriesAsync(int seriesId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TeamSelectionItem>>([]);
    }

    private sealed class StubSeasonCalendarProvider : ISeasonCalendarProvider
    {
        private readonly IReadOnlyList<CalendarItem> _calendar;

        public StubSeasonCalendarProvider(IReadOnlyList<CalendarItem> calendar) => _calendar = calendar;

        public Task<IReadOnlyList<CalendarItem>> GetDatedCalendarAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult(_calendar);
    }

    private sealed class StubSeasonDetailsService : ISeasonDetailsService
    {
        private readonly IReadOnlyList<EntryWithDrivers> _entries;

        public StubSeasonDetailsService(IReadOnlyList<EntryWithDrivers> entries) => _entries = entries;

        public Task<SeasonSummary?> GetSeasonSummaryAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult<SeasonSummary?>(null);

        public Task<IReadOnlyList<CalendarItem>> GetCalendarAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<CalendarItem>>([]);

        public Task<IReadOnlyList<DriverStandingRow>> GetDriverStandingsAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DriverStandingRow>>([]);

        public Task<IReadOnlyList<TeamStandingRow>> GetTeamStandingsAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TeamStandingRow>>([]);

        public Task<IReadOnlyList<EntryWithDrivers>> GetEntriesAsync(int seasonId, CancellationToken ct = default) =>
            Task.FromResult(_entries);
    }

    private sealed class StubSimulationContextFactory : IRaceWeekendSimulationContextFactory
    {
        private readonly RaceWeekendSimulationContext _context;

        public StubSimulationContextFactory(RaceWeekendSimulationContext context) => _context = context;

        public Task<RaceWeekendSimulationContext> CreateAsync(
            Guid gameId,
            RaceWeekendContext weekend,
            CancellationToken ct = default) =>
            Task.FromResult(_context);
    }

    private sealed class StubChampionshipService : IChampionshipService
    {
        public Task ApplyRaceResultAsync(Guid gameId, RaceResultPayload payload, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task<ChampionshipSnapshot> GetSnapshotAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubRulesResolver : IChampionshipRulesResolver
    {
        public Task<ResolvedRoundRules?> ResolveAsync(int seriesId, int seasonYear, int round, CancellationToken ct = default)
        {
            var rules = new ResolvedRoundRules(
                new WeekendFormat("standard", "Standard", []),
                new Dictionary<SessionType, ScoringProfile>
                {
                    [SessionType.FeatureRace] = new("feature", "Feature", [25m, 0m])
                });

            return Task.FromResult<ResolvedRoundRules?>(rules);
        }
    }

    private sealed class StubSeasonCatalog : ISeasonCatalog
    {
        private readonly Season _season;

        public StubSeasonCatalog(Season season) => _season = season;

        public Task<IReadOnlyList<Season>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Season>>([_season]);

        public Task<Season?> FindByIdAsync(int id, CancellationToken ct = default) =>
            Task.FromResult<Season?>(_season);

        public Task<IReadOnlyList<Season>> GetBySeriesIdAsync(int seriesId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Season>>([_season]);
    }

    private sealed class StubFinanceService : IFinanceService
    {
        public Task<FinanceSnapshotVm> GetSnapshotAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<FinanceSummaryVm> GetSummaryAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<FinancePageViewModel> GetFinancePageAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task RecordTransactionAsync(Guid gameId, int teamId, decimal amount, TransactionCategory category, string description, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task ProcessMonthlyObligationsAsync(Guid gameId, DateOnly previousDate, DateOnly currentDate, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task ProcessRaceWeekendCostsAsync(Guid gameId, int round, string raceName, CancellationToken ct = default) =>
            Task.CompletedTask;
    }
}
