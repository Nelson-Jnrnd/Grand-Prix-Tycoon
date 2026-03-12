using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Contracts;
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
            ("RaceWeekendService simulate path scores results", RaceWeekendServiceSimulateScoresAsync),
            ("Time progression processes crossed checkpoints in order", TimeProgressionProcessesCrossedCheckpointsAsync),
            ("Race weekend finalize delegates date progression", RaceWeekendFinalizeDelegatesTimeProgressionAsync)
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

        Assert(
            SerializeWeekendResult(first) == SerializeWeekendResult(second),
            "Expected resolver output to be deterministic for the same simulation context.");

        return Task.CompletedTask;
    }

    private static async Task RaceWeekendServiceSimulateScoresAsync()
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Test Save",
            1,
            "Formula Test",
            10,
            "Team A",
            new DateOnly(2026, 5, 1),
            2026,
            GameStatus.Active,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            SeasonPhase.InSeason,
            0);

        var weekend = new RaceWeekendContext(
            1,
            101,
            "British Grand Prix",
            "Silverstone",
            "United Kingdom",
            "Silverstone",
            new DateOnly(2026, 5, 10),
            [
                new EntryWithDrivers(1, "11", 10, "Team A", [new EntryDriverInfo(1, "Driver One", null)]),
                new EntryWithDrivers(2, "22", 20, "Team B", [new EntryDriverInfo(2, "Driver Two", null)])
            ]);

        var service = new RaceWeekendService(
            new StubGameSessionService(session),
            new StubSeasonCalendarProvider([
                new CalendarItem(101, 1, "British Grand Prix", null, "Silverstone", "United Kingdom", "Silverstone", new DateOnly(2026, 5, 10))
            ]),
            new StubSeasonDetailsService(weekend.Entries),
            new StubSimulationContextFactory(BuildContext(
                101,
                "British Grand Prix",
                "Silverstone",
                [
                    BuildEntrant(1, "Driver One", 10, "Team A", BalancedSnapshot(10)),
                    BuildEntrant(2, "Driver Two", 20, "Team B", PowerSnapshot(20))
                ],
                baseWeekend: weekend)),
            new AdvancedRaceWeekendResolver(new RaceWeekendSimulationBridge()),
            new StubChampionshipService(),
            new StubRulesResolver(),
            new ResultScorer(),
            new StubSeasonCatalog(new Season(2026, 1, "Formula Test", 2026)),
            new StubFinanceService(),
            new StubTimeProgressionService());

        var result = await service.SimulateAsync(gameId, 1).ConfigureAwait(false);

        Assert(result.Race.Results.Count == 2, "Expected two race results.");
        Assert(result.Race.Results[0].PointsAwarded > 0m, "Expected the race winner to receive points.");
        Assert(result.Race.Results[1].PointsAwarded == 0m, "Expected second place to score zero in the two-point test profile.");
    }

    private static async Task TimeProgressionProcessesCrossedCheckpointsAsync()
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Checkpoint Save",
            1,
            "Formula Test",
            10,
            "Team A",
            new DateOnly(2026, 1, 1),
            2026,
            GameStatus.Active,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var service = new TimeProgressionService(
            new StubGameSessionService(session),
            new StubSeasonCalendarProvider([
                new CalendarItem(101, 1, "Test Grand Prix", null, "Test Track", "Testland", "Test City", new DateOnly(2026, 3, 17))
            ]),
            new StubSeasonCatalog(new Season(2026, 1, "Formula Test", 2026)),
            new StubFinanceService { Health = FinancialHealth.Warning },
            new StubDevelopmentProcessor([
                new CompletedProjectAdvanceItem(Guid.NewGuid(), "Floor Upgrade", "Completed", new DateOnly(2026, 2, 15), 5)
            ]),
            new StubContractProcessor([
                new ContractAdvanceAlert(Guid.NewGuid(), "Alex Chief", "Chief Engineer", new DateOnly(2026, 2, 20), "Contract expired.", true)
            ]),
            new StubSeasonTransitionService(),
            new StubContractRepository([
                new Contract(10, "Team A", null, "Alex Chief", "Chief Engineer", new DateOnly(2025, 1, 1), new DateOnly(2026, 2, 20), 120_000m)
            ]),
            new StubCarRepository([
                new DevelopmentProject(Guid.NewGuid(), 10, "Floor Upgrade", PartCategory.Floor, DevelopmentArea.Aerodynamics, new DateOnly(2026, 1, 5), new DateOnly(2026, 2, 15), 100_000m, 5, 1)
            ]),
            new StubInboxService(),
            new TimeCheckpointPlanner());

        var result = await service.AdvanceAsync(gameId).ConfigureAwait(false);

        Assert(result is not null, "Expected an advance result.");
        Assert(result!.ReachedCheckpoint.Type == TimeCheckpointType.SeasonStart, "Expected season start to be the reached checkpoint.");
        Assert(result.NewDate == new DateOnly(2026, 3, 10), $"Expected season start date, got {result.NewDate}.");
        Assert(result.ProcessedCheckpoints.Count == 6, $"Expected six processed checkpoints, got {result.ProcessedCheckpoints.Count}.");
        Assert(result.CompletedProjects.Count == 1, "Expected one completed project.");
        Assert(result.ContractAlerts.Count == 1, "Expected one contract alert.");
        Assert(result.PlayerFinancialHealth == FinancialHealth.Warning, "Expected warning financial health.");
        Assert(result.Warnings.Count == 1, "Expected one financial warning.");
        Assert(session.Phase == SeasonPhase.InSeason, "Expected session phase to advance to InSeason.");
    }

    private static async Task RaceWeekendFinalizeDelegatesTimeProgressionAsync()
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Finalize Save",
            1,
            "Formula Test",
            10,
            "Team A",
            new DateOnly(2026, 5, 1),
            2026,
            GameStatus.Active,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            SeasonPhase.InSeason,
            0);

        var progression = new StubTimeProgressionService();
        var service = new RaceWeekendService(
            new StubGameSessionService(session),
            new StubSeasonCalendarProvider([
                new CalendarItem(101, 1, "British Grand Prix", null, "Silverstone", "United Kingdom", "Silverstone", new DateOnly(2026, 5, 10))
            ]),
            new StubSeasonDetailsService([
                new EntryWithDrivers(1, "11", 10, "Team A", [new EntryDriverInfo(1, "Driver One", null)]),
                new EntryWithDrivers(2, "22", 20, "Team B", [new EntryDriverInfo(2, "Driver Two", null)])
            ]),
            new StubSimulationContextFactory(BuildContext(
                101,
                "British Grand Prix",
                "Silverstone",
                [
                    BuildEntrant(1, "Driver One", 10, "Team A", BalancedSnapshot(10)),
                    BuildEntrant(2, "Driver Two", 20, "Team B", PowerSnapshot(20))
                ])),
            new AdvancedRaceWeekendResolver(new RaceWeekendSimulationBridge()),
            new StubChampionshipService(),
            new StubRulesResolver(),
            new ResultScorer(),
            new StubSeasonCatalog(new Season(2026, 1, "Formula Test", 2026)),
            new StubFinanceService(),
            progression);

        var simulated = await service.SimulateAsync(gameId, 1).ConfigureAwait(false);
        await service.FinalizeAsync(gameId, simulated).ConfigureAwait(false);

        Assert(session.CurrentRound == 1, "Expected finalize to complete the current round.");
        Assert(progression.AdvanceAfterRaceWeekendCalls == 1, "Expected finalize to delegate post-race progression.");
        Assert(progression.LastAdvancedRound == 1, "Expected delegated progression to target the finalized round.");
        Assert(progression.LastAdvancedRaceDate == new DateOnly(2026, 5, 10), "Expected delegated progression to use the race date.");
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
            round,
            raceId,
            raceName,
            trackName,
            "Country",
            "Locality",
            new DateOnly(2026, 1, 1),
            []);

        return new RaceWeekendSimulationContext(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            weekend,
            new TrackDemandProfileProvider().GetProfile(weekend),
            entrants,
            HashCode.Combine(raceId, raceName, trackName, round));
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

    private static string SerializeWeekendResult(RaceWeekendResult result)
    {
        var qualifying = string.Join("|", result.Qualifying.Grid.Select(g =>
            $"{g.DriverName}:{g.GridPosition}:{g.TeamName}"));
        var race = string.Join("|", result.Race.Results.Select(r =>
            $"{r.DriverName}:{r.FinishPosition}:{r.TeamName}:{r.IsClassified}:{r.PointsAwarded}"));

        return $"{qualifying}##{race}";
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

        public Task<RaceWeekendSimulationContext> CreateAsync(Guid gameId, RaceWeekendContext weekend, CancellationToken ct = default) =>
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
                new Dictionary<GrandPrixTycoon.Domain.ChampionshipRules.SessionType, ScoringProfile>
                {
                    [GrandPrixTycoon.Domain.ChampionshipRules.SessionType.FeatureRace] = new("feature", "Feature", [25m, 0m])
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
        public FinancialHealth Health { get; set; } = FinancialHealth.Healthy;

        public Task<FinanceSummaryVm> GetSummaryAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<FinanceSnapshotVm> GetSnapshotAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<FinancePageViewModel> GetFinancePageAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<FinanceAdvanceSummary> ProcessCheckpointAsync(Guid gameId, DateOnly previousDate, TimeCheckpoint checkpoint, CancellationToken ct = default)
        {
            var netChange = checkpoint.Type == TimeCheckpointType.MonthBoundary ? 100_000m : 0m;
            return Task.FromResult(new FinanceAdvanceSummary(netChange, netChange.ToString("0"), Health));
        }

        public Task ProcessRaceWeekendCostsAsync(Guid gameId, int round, string raceName, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task RecordTransactionAsync(Guid gameId, int teamId, decimal amount, TransactionCategory category, string description, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class StubDevelopmentProcessor : IDevelopmentTimeProcessor
    {
        private readonly IReadOnlyList<CompletedProjectAdvanceItem> _items;

        public StubDevelopmentProcessor(IReadOnlyList<CompletedProjectAdvanceItem> items) => _items = items;

        public Task<IReadOnlyList<CompletedProjectAdvanceItem>> ProcessCheckpointAsync(Guid gameId, DateOnly previousDate, TimeCheckpoint checkpoint, CancellationToken ct = default) =>
            Task.FromResult(checkpoint.Type == TimeCheckpointType.ProjectCompletion ? _items : (IReadOnlyList<CompletedProjectAdvanceItem>)[]);
    }

    private sealed class StubContractProcessor : IContractTimeProcessor
    {
        private readonly IReadOnlyList<ContractAdvanceAlert> _alerts;

        public StubContractProcessor(IReadOnlyList<ContractAdvanceAlert> alerts) => _alerts = alerts;

        public Task<IReadOnlyList<ContractAdvanceAlert>> ProcessCheckpointAsync(Guid gameId, DateOnly previousDate, TimeCheckpoint checkpoint, CancellationToken ct = default) =>
            Task.FromResult(checkpoint.Type == TimeCheckpointType.ContractDeadline ? _alerts : (IReadOnlyList<ContractAdvanceAlert>)[]);
    }

    private sealed class StubSeasonTransitionService : ISeasonTransitionService
    {
        public Task<IReadOnlyList<AdvanceWarning>> ProcessSeasonEndAsync(Guid gameId, DateOnly checkpointDate, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AdvanceWarning>>([]);
    }

    private sealed class StubContractRepository : IContractRepository
    {
        private readonly List<Contract> _contracts;

        public StubContractRepository(IReadOnlyList<Contract> contracts) => _contracts = contracts.ToList();

        public Task<Contract?> GetByIdAsync(Guid gameId, Guid contractId, CancellationToken ct = default) =>
            Task.FromResult(_contracts.FirstOrDefault(c => c.Id == contractId));

        public Task<IReadOnlyList<Contract>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Contract>>(_contracts.Where(c => c.TeamId == teamId).ToList());

        public Task<IReadOnlyList<Contract>> GetAllAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Contract>>(_contracts);

        public Task AddAsync(Guid gameId, Contract contract, CancellationToken ct = default)
        {
            _contracts.Add(contract);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Guid gameId, Contract contract, CancellationToken ct = default) => Task.CompletedTask;

        public Task DeleteAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
        {
            _contracts.RemoveAll(c => c.Id == contractId);
            return Task.CompletedTask;
        }
    }

    private sealed class StubCarRepository : ICarRepository
    {
        private readonly IReadOnlyList<DevelopmentProject> _projects;

        public StubCarRepository(IReadOnlyList<DevelopmentProject> projects) => _projects = projects;

        public Task<IReadOnlyList<PartSpec>> GetPartsForTeamAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>([]);

        public Task<IReadOnlyList<PartSpec>> GetPartHistoryForTeamAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>([]);

        public Task<IReadOnlyList<PartSpec>> GetAllPartsAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>([]);

        public Task AddPartAsync(Guid gameId, PartSpec part, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdatePartAsync(Guid gameId, PartSpec part, CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<DevelopmentProject>> GetProjectsForTeamAsync(Guid gameId, int teamId, ProjectStatus? statusFilter = null, CancellationToken ct = default)
        {
            var query = _projects.Where(p => p.TeamId == teamId);
            if (statusFilter.HasValue)
                query = query.Where(p => p.Status == statusFilter.Value);

            return Task.FromResult<IReadOnlyList<DevelopmentProject>>(query.ToList());
        }

        public Task<IReadOnlyList<DevelopmentProject>> GetAllActiveProjectsAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<DevelopmentProject>>(_projects.Where(p => p.Status == ProjectStatus.Active).ToList());

        public Task<DevelopmentProject?> GetProjectByIdAsync(Guid gameId, Guid projectId, CancellationToken ct = default) =>
            Task.FromResult(_projects.FirstOrDefault(p => p.Id == projectId));

        public Task AddProjectAsync(Guid gameId, DevelopmentProject project, CancellationToken ct = default) => Task.CompletedTask;

        public Task UpdateProjectAsync(Guid gameId, DevelopmentProject project, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class StubInboxService : IInboxService
    {
        public Task<InboxIndexVm> GetInboxAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<int> GetUnreadCountAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult(0);

        public Task MarkReadAsync(Guid gameId, Guid itemId, CancellationToken ct = default) => Task.CompletedTask;

        public Task MarkAllReadAsync(Guid gameId, CancellationToken ct = default) => Task.CompletedTask;

        public Task AddItemAsync(Guid gameId, int teamId, string title, string body, string severity, string? deepLinkSegment = null, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class StubTimeProgressionService : ITimeProgressionService
    {
        public int AdvanceAfterRaceWeekendCalls { get; private set; }
        public int LastAdvancedRound { get; private set; }
        public DateOnly LastAdvancedRaceDate { get; private set; }

        public Task<AdvanceResult?> AdvanceAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<AdvanceResult> AdvanceAfterRaceWeekendAsync(Guid gameId, int round, DateOnly raceDate, CancellationToken ct = default)
        {
            AdvanceAfterRaceWeekendCalls++;
            LastAdvancedRound = round;
            LastAdvancedRaceDate = raceDate;

            var checkpoint = new TimeCheckpoint(TimeCheckpointType.RaceWeekend, raceDate, $"Round {round}", true, Round: round);
            var eventModel = new SeasonEvent(SeasonEventType.RaceWeekend, raceDate, $"Round {round}", round, null, true);

            return Task.FromResult(new AdvanceResult(
                eventModel,
                raceDate,
                raceDate,
                checkpoint,
                [],
                new FinanceAdvanceSummary(0m, "0", FinancialHealth.Healthy),
                [],
                [],
                [],
                false,
                false));
        }

        public Task<SeasonProgressInfo> GetProgressAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }
}
