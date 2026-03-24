using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Application.Game.Staff;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Management.Countries;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.Management.Personnel;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;
using GrandPrixTycoon.Infrastructure.Championship;
using GrandPrixTycoon.Infrastructure.Contracts;
using GrandPrixTycoon.Infrastructure.RaceWeekend;
using RulesSessionType = GrandPrixTycoon.Domain.ChampionshipRules.SessionType;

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
            ("Bridge disables energy deployment where the series profile forbids it", BridgeDisablesEnergyDeploymentInNonEnergySeriesAsync),
            ("Spec simulation profile compresses hardware spread", SpecProfileCompressesHardwareSpreadAsync),
            ("Bridge explanation reflects track-fit strengths", BridgeExplanationReflectsTrackFitAsync),
            ("Setup hook changes extracted pace without changing raw car state", SetupHookChangesExtractedPaceAsync),
            ("Advanced resolver is deterministic", AdvancedResolverIsDeterministicAsync),
            ("Rules validator accepts configured profiles", RulesValidatorAcceptsConfiguredProfilesAsync),
            ("RaceWeekendService simulate path scores results", RaceWeekendServiceSimulateScoresAsync),
            ("Officializer accumulates sprint and feature race points", OfficializerAccumulatesChampionshipSessionsAsync),
            ("Officializer rejects missing required championship session", OfficializerRejectsMissingRequiredSessionAsync),
            ("Time progression processes crossed checkpoints in order", TimeProgressionProcessesCrossedCheckpointsAsync),
            ("Time progression marks session failed on finance failure", TimeProgressionMarksSessionFailedOnFinanceFailureAsync),
            ("Time progression blocks unsafe retry after partial failure", TimeProgressionBlocksUnsafeRetryAfterPartialFailureAsync),
            ("Race weekend finalize delegates date progression", RaceWeekendFinalizeDelegatesTimeProgressionAsync),
            ("Championship service applies official round and projects season state", ChampionshipServiceAppliesOfficialRoundAsync),
            ("Championship service rejects non sequential round application", ChampionshipServiceRejectsNonSequentialRoundAsync),
            ("Finance service syncs contract salary obligations", FinanceServiceSyncsContractSalaryObligationAsync),
            ("Finance service blocks discretionary spend when reserves are critical", FinanceServiceBlocksCriticalDiscretionarySpendAsync),
            ("Car development forecast improves with stronger technical staff", CarDevelopmentForecastImprovesWithStrongerStaffAsync),
            ("Car development penalizes missing specialist lead", CarDevelopmentPenalizesMissingLeadAsync),
            ("Car development freezes launch snapshot for in-flight projects", CarDevelopmentFreezesLaunchSnapshotAsync)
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

        Assert(lowSpeed.SessionPace.QualifyingPace > power.SessionPace.QualifyingPace,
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

        Assert(power.SessionPace.QualifyingPace > lowSpeed.SessionPace.QualifyingPace,
            "Expected the power car to outperform the low-speed car on a Monza-style profile.");

        return Task.CompletedTask;
    }

    private static Task TrackProfileProviderFallsBackAsync()
    {
        var provider = new TrackDemandProfileProvider();
        var profile = provider.GetProfile(new RaceWeekendContext(
            SeriesId: 1,
            Round: 1,
            RaceId: 9999,
            TrackId: null,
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

    private static Task BridgeDisablesEnergyDeploymentInNonEnergySeriesAsync()
    {
        var bridge = new RaceWeekendSimulationBridge();
        var f1Context = BuildContext(
            raceId: 12,
            raceName: "Italian Grand Prix",
            trackName: "Monza",
            [BuildEntrant(1, "Energy Driver", 10, "Team A", PowerSnapshot(10))],
            seriesSlug: SeriesSlug.F1);
        var f2Context = BuildContext(
            raceId: 12,
            raceName: "Italian Grand Prix",
            trackName: "Monza",
            [BuildEntrant(1, "Energy Driver", 10, "Team A", PowerSnapshot(10))],
            seriesSlug: SeriesSlug.F2);

        var f1Profile = bridge.Build(f1Context).Entrants.Single();
        var f2Profile = bridge.Build(f2Context).Entrants.Single();

        Assert(f1Profile.SessionPace.QualifyingPace > f2Profile.SessionPace.QualifyingPace,
            "Expected energy-enabled series profile to extract more pace from the same power package.");
        Assert(f2Profile.Explanation.ModifierNotes.Any(x => x.Contains("Energy deployment is inactive", StringComparison.OrdinalIgnoreCase)),
            "Expected explanation to report inactive energy deployment in a non-energy series.");

        return Task.CompletedTask;
    }

    private static Task SpecProfileCompressesHardwareSpreadAsync()
    {
        var bridge = new RaceWeekendSimulationBridge();
        var f1 = bridge.Build(BuildContext(
            raceId: 13,
            raceName: "Monaco Grand Prix",
            trackName: "Monaco",
            [
                BuildEntrant(1, "Strong", 10, "Team A", LowSpeedSnapshot(10)),
                BuildEntrant(2, "Weak", 20, "Team B", BalancedSnapshot(20))
            ],
            seriesSlug: SeriesSlug.F1));
        var f2 = bridge.Build(BuildContext(
            raceId: 13,
            raceName: "Monaco Grand Prix",
            trackName: "Monaco",
            [
                BuildEntrant(1, "Strong", 10, "Team A", LowSpeedSnapshot(10)),
                BuildEntrant(2, "Weak", 20, "Team B", BalancedSnapshot(20))
            ],
            seriesSlug: SeriesSlug.F2));

        var f1Spread = Math.Abs(f1.Entrants[0].SessionPace.QualifyingPace - f1.Entrants[1].SessionPace.QualifyingPace);
        var f2Spread = Math.Abs(f2.Entrants[0].SessionPace.QualifyingPace - f2.Entrants[1].SessionPace.QualifyingPace);

        Assert(f2Spread < f1Spread,
            "Expected spec-series simulation profile to compress hardware-driven pace spread.");

        return Task.CompletedTask;
    }

    private static Task BridgeExplanationReflectsTrackFitAsync()
    {
        var bridge = new RaceWeekendSimulationBridge();
        var result = bridge.Build(BuildContext(
            raceId: 14,
            raceName: "Italian Grand Prix",
            trackName: "Monza",
            [BuildEntrant(1, "Power Driver", 10, "Team A", PowerSnapshot(10))]));

        var explanation = result.Entrants.Single().Explanation;
        Assert(explanation.Strengths.Any(x =>
                x.Contains("Power Output", StringComparison.OrdinalIgnoreCase) ||
                x.Contains("Drag Efficiency", StringComparison.OrdinalIgnoreCase)),
            "Expected Monza-style explanation to surface straight-line strengths.");

        return Task.CompletedTask;
    }

    private static Task SetupHookChangesExtractedPaceAsync()
    {
        var bridge = new RaceWeekendSimulationBridge();
        var baseline = bridge.Build(BuildContext(
            raceId: 15,
            raceName: "British Grand Prix",
            trackName: "Silverstone",
            [BuildEntrant(1, "Baseline", 10, "Team A", BalancedSnapshot(10))]));
        var weakSetup = bridge.Build(BuildContext(
            raceId: 15,
            raceName: "British Grand Prix",
            trackName: "Silverstone",
            [BuildEntrant(
                1,
                "Baseline",
                10,
                "Team A",
                BalancedSnapshot(10),
                setupBalanceState: DriverSimulationNeutralDefaults.BuildNeutralSetupBalanceState() with
                {
                    GlobalExtraction = 0.94,
                    Consistency = 0.97
                })]));

        Assert(
            weakSetup.Entrants.Single().SessionPace.QualifyingPace < baseline.Entrants.Single().SessionPace.QualifyingPace,
            "Expected weaker setup hook to reduce extracted pace without changing the raw car snapshot.");
        Assert(
            weakSetup.Entrants.Single().BaseCarAttributes.SequenceEqual(baseline.Entrants.Single().BaseCarAttributes),
            "Expected setup hook to leave stored car attributes unchanged.");

        return Task.CompletedTask;
    }

    private static Task AdvancedResolverIsDeterministicAsync()
    {
        var resolver = new AdvancedRaceWeekendResolver(
            new RaceWeekendSimulationBridge(),
            new Step8BridgeArtifactStore());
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
            1,
            101,
            null,
            "British Grand Prix",
            "Silverstone",
            "United Kingdom",
            "Silverstone",
            new DateOnly(2026, 5, 10),
            [
                new EntryWithDrivers(1, "11", 10, "Team A", [new EntryDriverInfo(1, "Driver One", null)]),
                new EntryWithDrivers(2, "22", 20, "Team B", [new EntryDriverInfo(2, "Driver Two", null)])
            ]);

        var artifactStore = new Step8BridgeArtifactStore();
        var service = new RaceWeekendService(
            new InMemoryDriverStep8StateRepository(),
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
            new AdvancedRaceWeekendResolver(new RaceWeekendSimulationBridge(), artifactStore),
            new StubChampionshipService(),
            new StubRulesResolver(),
            CreateOfficializer(),
            new StubSeasonCatalog(new Season(2026, 1, "Formula Test", 2026)),
            new StubFinanceService(),
            new StubTimeProgressionService(),
            new InMemoryCompletionRepository(),
            new DriverWeekendObservabilityService(artifactStore),
            new StubDriverInsightService(),
            artifactStore);

        var result = await service.SimulateAsync(gameId, 1).ConfigureAwait(false);

        var classification = result.FeatureRaceSession?.Classification ?? [];
        Assert(classification.Count == 2, "Expected two race results.");
        Assert(classification[0].PointsAwarded > 0m, "Expected the race winner to receive points.");
        Assert(classification[1].PointsAwarded == 0m, "Expected second place to score zero in the two-point test profile.");
    }

    private static Task RulesValidatorAcceptsConfiguredProfilesAsync()
    {
        var validator = new ChampionshipRulesValidator();
        validator.ValidateConfiguredProfiles();
        return Task.CompletedTask;
    }

    private static Task OfficializerAccumulatesChampionshipSessionsAsync()
    {
        var officializer = CreateOfficializer();
        var rules = new ResolvedRoundRules(
            "f2-2017+",
            SeriesSlug.F2,
            2026,
            1,
            "f2-standard",
            WeekendFormats.F2Standard,
            new Dictionary<RulesSessionType, ScoringProfile>
            {
                [RulesSessionType.SprintRace] = ScoringProfiles.F2Sprint,
                [RulesSessionType.FeatureRace] = ScoringProfiles.F2Feature
            },
            new HashSet<RulesSessionType> { RulesSessionType.SprintRace, RulesSessionType.FeatureRace },
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false);

        var raw = new RawWeekendOutcome(
            1,
            101,
            "Sprint Weekend",
            "TestResolver",
            [
                new RawSessionResult(
                    RulesSessionType.Qualifying,
                    "Qualifying",
                    WeekendSessionResultKind.Grid,
                    [
                        new RawQualifyingEntry(1, 1, "Driver One", 10, "Team A", 1),
                        new RawQualifyingEntry(2, 2, "Driver Two", 20, "Team B", 2)
                    ],
                    []),
                new RawSessionResult(
                    RulesSessionType.SprintRace,
                    "Sprint Race",
                    WeekendSessionResultKind.Classification,
                    [],
                    [
                        new RawClassificationEntry(1, 1, "Driver One", 10, "Team A", 1, RawClassificationStatus.Classified, null),
                        new RawClassificationEntry(2, 2, "Driver Two", 20, "Team B", 2, RawClassificationStatus.Classified, null)
                    ]),
                new RawSessionResult(
                    RulesSessionType.FeatureRace,
                    "Feature Race",
                    WeekendSessionResultKind.Classification,
                    [],
                    [
                        new RawClassificationEntry(1, 1, "Driver One", 10, "Team A", 2, RawClassificationStatus.Classified, null),
                        new RawClassificationEntry(2, 2, "Driver Two", 20, "Team B", 1, RawClassificationStatus.Classified, null)
                    ])
            ]);

        var official = officializer.Officialize(raw, rules, 2026, "Test");

        Assert(official.ChampionshipResult.SessionResults.Count == 2, "Expected sprint and feature race championship session results.");
        Assert(official.ChampionshipResult.DriverResults.Single(r => r.DriverName == "Driver One").PointsAwarded == 28m,
            "Expected sprint and feature race points to accumulate for Driver One.");
        Assert(official.ChampionshipResult.DriverResults.Single(r => r.DriverName == "Driver Two").PointsAwarded == 33m,
            "Expected sprint and feature race points to accumulate for Driver Two.");
        return Task.CompletedTask;
    }

    private static Task OfficializerRejectsMissingRequiredSessionAsync()
    {
        var officializer = CreateOfficializer();
        var rules = new ResolvedRoundRules(
            "f2-2017+",
            SeriesSlug.F2,
            2026,
            1,
            "f2-standard",
            WeekendFormats.F2Standard,
            new Dictionary<RulesSessionType, ScoringProfile>
            {
                [RulesSessionType.SprintRace] = ScoringProfiles.F2Sprint,
                [RulesSessionType.FeatureRace] = ScoringProfiles.F2Feature
            },
            new HashSet<RulesSessionType> { RulesSessionType.SprintRace, RulesSessionType.FeatureRace },
            TeamPointsPolicy.SumAllDrivers,
            SupportsAmendments: false);

        var raw = new RawWeekendOutcome(
            1,
            101,
            "Incomplete Weekend",
            "TestResolver",
            [
                new RawSessionResult(
                    RulesSessionType.FeatureRace,
                    "Feature Race",
                    WeekendSessionResultKind.Classification,
                    [],
                    [
                        new RawClassificationEntry(1, 1, "Driver One", 10, "Team A", 1, RawClassificationStatus.Classified, null)
                    ])
            ]);

        var ex = RecordException(() => officializer.Officialize(raw, rules, 2026, "Test"));
        Assert(ex is InvalidOperationException, "Expected missing sprint session to be rejected.");
        return Task.CompletedTask;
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
            new StubChampionshipService(session),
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
            new TimeCheckpointPlanner(),
            new InMemoryTimeProgressionWorkflowRepository());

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
        var artifactStore = new Step8BridgeArtifactStore();
        var service = new RaceWeekendService(
            new InMemoryDriverStep8StateRepository(),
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
            new AdvancedRaceWeekendResolver(new RaceWeekendSimulationBridge(), artifactStore),
            new StubChampionshipService(session),
            new StubRulesResolver(),
            CreateOfficializer(),
            new StubSeasonCatalog(new Season(2026, 1, "Formula Test", 2026)),
            new StubFinanceService(),
            progression,
            new InMemoryCompletionRepository(),
            new DriverWeekendObservabilityService(artifactStore),
            new StubDriverInsightService(),
            artifactStore);

        var simulated = await service.SimulateAsync(gameId, 1).ConfigureAwait(false);
        var completion = await service.FinalizeAsync(gameId, simulated).ConfigureAwait(false);

        Assert(session.CurrentRound == 1, "Expected finalize to complete the current round.");
        Assert(progression.AdvanceAfterRaceWeekendCalls == 1, "Expected finalize to delegate post-race progression.");
        Assert(progression.LastAdvancedRound == 1, "Expected delegated progression to target the finalized round.");
        Assert(progression.LastAdvancedRaceDate == new DateOnly(2026, 5, 10), "Expected delegated progression to use the race date.");
        Assert(completion.OfficialWeekend.ChampionshipResult.TeamResults.Count == 2, "Expected team results in completion envelope.");
        Assert(completion.ChampionshipApplyResult.TeamDeltas.Count == 2, "Expected authoritative team delta payload in completion envelope.");
    }

    private static async Task TimeProgressionMarksSessionFailedOnFinanceFailureAsync()
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Failed Save",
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
            new StubChampionshipService(session),
            new StubSeasonCalendarProvider([
                new CalendarItem(101, 1, "Test Grand Prix", null, "Test Track", "Testland", "Test City", new DateOnly(2026, 3, 17))
            ]),
            new StubSeasonCatalog(new Season(2026, 1, "Formula Test", 2026)),
            new StubFinanceService { Health = FinancialHealth.Failed },
            new StubDevelopmentProcessor([]),
            new StubContractProcessor([]),
            new StubSeasonTransitionService(),
            new StubContractRepository([]),
            new StubCarRepository([]),
            new StubInboxService(),
            new TimeCheckpointPlanner(),
            new InMemoryTimeProgressionWorkflowRepository());

        var result = await service.AdvanceAsync(gameId).ConfigureAwait(false);

        Assert(result is not null, "Expected an advance result.");
        Assert(result!.PlayerFinancialHealth == FinancialHealth.Failed, "Expected failed financial health.");
        Assert(session.Status == GameStatus.Failed, "Expected session status to move to Failed.");
    }

    private static async Task FinanceServiceSyncsContractSalaryObligationAsync()
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Finance Save",
            1,
            "Formula Test",
            10,
            "Team A",
            new DateOnly(2026, 1, 1),
            2026,
            GameStatus.Active,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var repository = new InMemoryFinanceRepository();
        await repository.UpsertStateAsync(gameId, new TeamFinanceState(10, 2_000_000m, 8_000_000m, 202601)).ConfigureAwait(false);
        var service = new FinanceService(
            repository,
            new StubGameSessionService(session),
            new StubSeriesSlugResolver(),
            new StubCarRepository([]));

        var contract = new Contract(
            Guid.NewGuid(),
            10,
            "Team A",
            null,
            "Alex Driver",
            "Driver",
            new DateOnly(2026, 1, 1),
            new DateOnly(2027, 1, 1),
            1_200_000m);

        await service.SyncContractSalaryObligationAsync(gameId, contract).ConfigureAwait(false);
        var created = await repository.GetObligationByReferenceAsync(
            gameId,
            10,
            FinanceService.BuildContractSalaryReference(contract.Id)).ConfigureAwait(false);

        Assert(created is not null, "Expected salary obligation to be created.");
        Assert(created!.MonthlyAmount == -100_000m, "Expected monthly salary obligation to match annual salary.");

        contract.Renew(new DateOnly(2028, 1, 1), 2_400_000m);
        await service.SyncContractSalaryObligationAsync(gameId, contract).ConfigureAwait(false);
        var updated = await repository.GetObligationByReferenceAsync(
            gameId,
            10,
            FinanceService.BuildContractSalaryReference(contract.Id)).ConfigureAwait(false);

        Assert(updated is not null, "Expected updated salary obligation.");
        Assert(updated!.MonthlyAmount == -200_000m, "Expected renewed salary obligation to update monthly burn.");
        Assert(updated.EndDate == new DateOnly(2028, 1, 1), "Expected obligation end date to match renewed contract.");
    }

    private static async Task TimeProgressionBlocksUnsafeRetryAfterPartialFailureAsync()
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Workflow Failure Save",
            1,
            "Formula Test",
            10,
            "Team A",
            new DateOnly(2026, 1, 1),
            2026,
            GameStatus.Active,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var workflowRepository = new InMemoryTimeProgressionWorkflowRepository();
        var service = new TimeProgressionService(
            new StubGameSessionService(session),
            new StubChampionshipService(session),
            new StubSeasonCalendarProvider([
                new CalendarItem(101, 1, "Test Grand Prix", null, "Test Track", "Testland", "Test City", new DateOnly(2026, 3, 17))
            ]),
            new StubSeasonCatalog(new Season(2026, 1, "Formula Test", 2026)),
            new StubFinanceService { Health = FinancialHealth.Healthy },
            new ThrowingDevelopmentProcessor(),
            new StubContractProcessor([]),
            new StubSeasonTransitionService(),
            new StubContractRepository([]),
            new StubCarRepository([
                new DevelopmentProject(Guid.NewGuid(), 10, "Floor Upgrade", PartCategory.Floor, DevelopmentArea.Aerodynamics, new DateOnly(2026, 1, 5), new DateOnly(2026, 2, 15), 100_000m, 5, 1)
            ]),
            new StubInboxService(),
            new TimeCheckpointPlanner(),
            workflowRepository);

        var ex = await RecordExceptionAsync(() => service.AdvanceAsync(gameId));
        Assert(ex is InvalidOperationException, "Expected first progression attempt to fail.");

        var retryEx = await RecordExceptionAsync(() => service.AdvanceAsync(gameId));
        Assert(retryEx is InvalidOperationException, "Expected retry to be blocked.");
        Assert(retryEx!.Message.Contains("blocked", StringComparison.OrdinalIgnoreCase), "Expected retry failure to mention blocked workflow state.");
    }

    private static async Task FinanceServiceBlocksCriticalDiscretionarySpendAsync()
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Finance Save",
            1,
            "Formula Test",
            10,
            "Team A",
            new DateOnly(2026, 1, 1),
            2026,
            GameStatus.Active,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        var repository = new InMemoryFinanceRepository();
        await repository.UpsertStateAsync(gameId, new TeamFinanceState(10, 500_000m, 8_000_000m, 202601)).ConfigureAwait(false);
        await repository.AddObligationAsync(gameId, new RecurringObligation(
            Guid.NewGuid(),
            10,
            "Operating Costs",
            -800_000m,
            TransactionCategory.OperatingCost,
            session.CurrentDate)).ConfigureAwait(false);

        var service = new FinanceService(
            repository,
            new StubGameSessionService(session),
            new StubSeriesSlugResolver(),
            new StubCarRepository([]));

        var ex = await RecordExceptionAsync(() => service.EnsureCanCommitAsync(gameId, 100_000m, "launching a project")).ConfigureAwait(false);
        Assert(ex is InvalidOperationException, "Expected critical treasury state to block discretionary spending.");
    }

    private static async Task CarDevelopmentForecastImprovesWithStrongerStaffAsync()
    {
        var strongService = BuildCarDevelopmentHarness(SeriesSlug.F1, BuildStrongTechnicalDepartment());
        var weakService = BuildCarDevelopmentHarness(SeriesSlug.F1, BuildWeakTechnicalDepartment());

        var strongPage = await strongService.Service.GetDevelopmentPageAsync(strongService.GameId).ConfigureAwait(false);
        var weakPage = await weakService.Service.GetDevelopmentPageAsync(weakService.GameId).ConfigureAwait(false);

        var strongOption = strongPage.LaunchOptions.First(x => x.Area == DevelopmentArea.Aerodynamics && x.TargetPartCategory == PartCategory.FrontWing);
        var weakOption = weakPage.LaunchOptions.First(x => x.Area == DevelopmentArea.Aerodynamics && x.TargetPartCategory == PartCategory.FrontWing);

        Assert(strongOption.ExpectedGain > weakOption.ExpectedGain,
            "Expected stronger technical staff to improve projected development gain.");
        Assert(strongOption.EstimatedDurationDays < weakOption.EstimatedDurationDays,
            "Expected stronger technical staff to reduce planned project duration.");
        Assert(strongPage.StaffCapacityBonus > weakPage.StaffCapacityBonus,
            "Expected stronger technical staff to add more department capacity.");
    }

    private static async Task CarDevelopmentPenalizesMissingLeadAsync()
    {
        var fullService = BuildCarDevelopmentHarness(SeriesSlug.F1, BuildStrongTechnicalDepartment());
        var noAeroService = BuildCarDevelopmentHarness(SeriesSlug.F1, BuildStrongTechnicalDepartment(withChiefAero: false));

        var fullPage = await fullService.Service.GetDevelopmentPageAsync(fullService.GameId).ConfigureAwait(false);
        var noAeroPage = await noAeroService.Service.GetDevelopmentPageAsync(noAeroService.GameId).ConfigureAwait(false);

        var fullOption = fullPage.LaunchOptions.First(x => x.Area == DevelopmentArea.Aerodynamics && x.TargetPartCategory == PartCategory.FrontWing);
        var noAeroOption = noAeroPage.LaunchOptions.First(x => x.Area == DevelopmentArea.Aerodynamics && x.TargetPartCategory == PartCategory.FrontWing);

        Assert(noAeroOption.ExpectedGain < fullOption.ExpectedGain,
            "Expected missing aero leadership to reduce projected aerodynamic gain.");
        Assert(noAeroOption.UnderperformanceRiskLabel != fullOption.UnderperformanceRiskLabel,
            "Expected missing aero leadership to change the visible execution risk.");
        Assert(noAeroPage.DepartmentRisks.Any(x => x.Contains("Aero", StringComparison.OrdinalIgnoreCase)),
            "Expected the department summary to call out missing aero leadership.");
    }

    private static async Task CarDevelopmentFreezesLaunchSnapshotAsync()
    {
        var harness = BuildCarDevelopmentHarness(SeriesSlug.F1, BuildWeakTechnicalDepartment());
        var request = new LaunchProjectRequest(PartCategory.FrontWing, DevelopmentArea.Aerodynamics, null);

        var projectId = await harness.Service.LaunchProjectAsync(harness.GameId, request).ConfigureAwait(false);
        var launchedProject = await harness.CarRepository.GetProjectByIdAsync(harness.GameId, projectId).ConfigureAwait(false);
        Assert(launchedProject?.ExecutionPlan is not null, "Expected launched project to store a frozen execution plan.");

        var frozenTarget = launchedProject!.ExecutionPlan!.ExpectedGainTarget;
        var frozenLeadRole = launchedProject.ExecutionPlan.LeadRoleDisplay;

        harness.StaffRepository.SetTeamStaff(harness.GameId, harness.Session.TeamId, BuildStrongTechnicalDepartment());

        var upgradedPage = await harness.Service.GetDevelopmentPageAsync(harness.GameId).ConfigureAwait(false);
        var upgradedOption = upgradedPage.LaunchOptions.First(x => x.Area == DevelopmentArea.Aerodynamics && x.TargetPartCategory == PartCategory.FrontWing);
        Assert(upgradedOption.ExpectedGain > frozenTarget,
            "Expected a newly planned project to reflect stronger replacement staff.");

        var checkpoint = new TimeCheckpoint(TimeCheckpointType.ProjectCompletion, launchedProject.ExpectedCompletionDate, launchedProject.Name, false);
        var processed = await harness.Service.ProcessCheckpointAsync(harness.GameId, harness.Session.CurrentDate, checkpoint).ConfigureAwait(false);
        Assert(processed.Count == 1, "Expected the launched project to complete on its planned checkpoint.");

        var completedProject = await harness.CarRepository.GetProjectByIdAsync(harness.GameId, projectId).ConfigureAwait(false);
        Assert(completedProject?.OutcomeBreakdown is not null, "Expected completion to capture an outcome breakdown.");
        Assert(completedProject!.OutcomeBreakdown!.ExpectedGainTarget == frozenTarget,
            "Expected completion to use the stored launch snapshot instead of live staff.");
        Assert(completedProject.ExecutionPlan!.LeadRoleDisplay == frozenLeadRole,
            "Expected the stored execution plan to remain unchanged after staff replacement.");
    }

    private static async Task ChampionshipServiceAppliesOfficialRoundAsync()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"gpt_championship_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var gameId = Guid.NewGuid();
            var session = new GameSession(
                gameId,
                "Championship Save",
                1,
                "Formula Test",
                10,
                "Team A",
                new DateOnly(2026, 1, 1),
                2026,
                GameStatus.Active,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                SeasonPhase.InSeason,
                0);

            var entries = new List<EntryWithDrivers>
            {
                new(1, "11", 10, "Team A", [new EntryDriverInfo(1, "Driver One", null)]),
                new(2, "22", 20, "Team B", [new EntryDriverInfo(2, "Driver Two", null)])
            };

            var calendar = new List<CalendarItem>
            {
                new(101, 1, "British Grand Prix", null, "Silverstone", "United Kingdom", "Silverstone", new DateOnly(2026, 5, 10)),
                new(102, 2, "Italian Grand Prix", null, "Monza", "Italy", "Monza", new DateOnly(2026, 5, 24))
            };

            var service = new ChampionshipService(
                new SqliteChampionshipRepository(new SqliteGameStateDatabase(tempDir)),
                new StubGameSessionService(session),
                new StubSeasonDetailsService(entries),
                new StubSeasonCalendarProvider(calendar));

            var applyResult = await service.ApplyOfficialRoundResultAsync(gameId, new OfficialRoundResult(
                2026,
                1,
                101,
                "British Grand Prix",
                SeriesSlug.F1,
                "f1-2010-2020",
                "f1-standard",
                TeamPointsPolicy.SumAllDrivers,
                OfficialRoundResultStatus.Official,
                1,
                "Test",
                [],
                [
                    new OfficialDriverResultEntry(1, "Driver One", 10, "Team A", 1, 25m, true),
                    new OfficialDriverResultEntry(2, "Driver Two", 20, "Team B", 2, 18m, true)
                ],
                [
                    new OfficialTeamResultEntry(10, "Team A", 1, 25m),
                    new OfficialTeamResultEntry(20, "Team B", 2, 18m)
                ])).ConfigureAwait(false);

            var snapshot = await service.GetSnapshotAsync(gameId).ConfigureAwait(false);
            var summary = await service.GetSeasonSummaryAsync(gameId).ConfigureAwait(false);

            Assert(snapshot.CurrentRound == 1, $"Expected current round 1, got {snapshot.CurrentRound}.");
            Assert(snapshot.CompletedRounds == 1, $"Expected one completed round, got {snapshot.CompletedRounds}.");
            Assert(snapshot.RemainingRounds == 1, $"Expected one remaining round, got {snapshot.RemainingRounds}.");
            Assert(snapshot.NextRound == 2, $"Expected next round 2, got {snapshot.NextRound}.");
            Assert(snapshot.TeamStandings[0].TeamName == "Team A", "Expected Team A to lead the standings.");
            Assert(snapshot.DriverStandings[0].DriverName == "Driver One", "Expected Driver One to lead the standings.");
            Assert(summary.TeamChampion?.TeamName == "Team A", "Expected Team A to be current team leader in season summary.");
            Assert(session.CurrentRound == 1, "Expected session current round to mirror championship state.");
            Assert(applyResult.DriverDeltas[0].PointsGained == 25m, "Expected driver delta points to match the official round result.");
        }
        finally
        {
            TryDeleteDirectory(tempDir);
        }
    }

    private static async Task ChampionshipServiceRejectsNonSequentialRoundAsync()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"gpt_championship_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            var gameId = Guid.NewGuid();
            var session = new GameSession(
                gameId,
                "Championship Validation Save",
                1,
                "Formula Test",
                10,
                "Team A",
                new DateOnly(2026, 1, 1),
                2026,
                GameStatus.Active,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                SeasonPhase.InSeason,
                0);

            var service = new ChampionshipService(
                new SqliteChampionshipRepository(new SqliteGameStateDatabase(tempDir)),
                new StubGameSessionService(session),
                new StubSeasonDetailsService([
                    new EntryWithDrivers(1, "11", 10, "Team A", [new EntryDriverInfo(1, "Driver One", null)])
                ]),
                new StubSeasonCalendarProvider([
                    new CalendarItem(101, 1, "British Grand Prix", null, "Silverstone", "United Kingdom", "Silverstone", new DateOnly(2026, 5, 10)),
                    new CalendarItem(102, 2, "Italian Grand Prix", null, "Monza", "Italy", "Monza", new DateOnly(2026, 5, 24))
                ]));

            var ex = await RecordExceptionAsync(() => service.ApplyOfficialRoundResultAsync(gameId, new OfficialRoundResult(
                2026,
                2,
                102,
                "Italian Grand Prix",
                SeriesSlug.F1,
                "f1-2010-2020",
                "f1-standard",
                TeamPointsPolicy.SumAllDrivers,
                OfficialRoundResultStatus.Official,
                1,
                "Test",
                [],
                [
                    new OfficialDriverResultEntry(1, "Driver One", 10, "Team A", 1, 25m, true)
                ],
                [
                    new OfficialTeamResultEntry(10, "Team A", 1, 25m)
                ]))).ConfigureAwait(false);

            Assert(ex is InvalidOperationException, "Expected non-sequential round application to be rejected.");
        }
        finally
        {
            TryDeleteDirectory(tempDir);
        }
    }

    private static RaceWeekendSimulationContext BuildContext(
        int raceId,
        string raceName,
        string trackName,
        IReadOnlyList<SimulationEntrant> entrants,
        int round = 1,
        string seriesSlug = SeriesSlug.F1,
        RaceWeekendContext? baseWeekend = null)
    {
        var weekend = baseWeekend ?? new RaceWeekendContext(
            1,
            round,
            raceId,
            null,
            raceName,
            trackName,
            "Country",
            "Locality",
            new DateOnly(2026, 1, 1),
            []);

        var seriesProfile = new SeriesSimulationProfileProvider(new SeriesSimulationProfileValidator()).GetProfile(seriesSlug);

        return new RaceWeekendSimulationContext(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            weekend,
            seriesSlug,
            new TrackDemandProfileProvider().GetProfile(weekend),
            seriesProfile,
            entrants,
            HashCode.Combine(raceId, raceName, trackName, round));
    }

    private static SimulationEntrant BuildEntrant(
        long driverPageId,
        string driverName,
        int teamId,
        string teamName,
        CarSnapshot snapshot,
        DriverSimulationFoundation? driverFoundation = null,
        SetupBalanceState? setupBalanceState = null,
        TireSetState? tireState = null,
        VehiclePerformanceState? vehiclePerformanceState = null)
    {
        return new SimulationEntrant(
            driverPageId,
            driverName,
            teamId,
            teamName,
            teamId,
            snapshot,
            driverFoundation ?? BuildDriverFoundation(
                driverPageId,
                driverName,
                teamId,
                teamName,
                setupBalanceState,
                tireState,
                vehiclePerformanceState));
    }

    private static DriverSimulationFoundation BuildDriverFoundation(
        long driverPageId,
        string driverName,
        int teamId,
        string teamName,
        SetupBalanceState? setupBalanceState = null,
        TireSetState? tireState = null,
        VehiclePerformanceState? vehiclePerformanceState = null)
    {
        var profileTruth = new DriverProfileTruth(
            new DriverPaceProfile(65d, 65d, 65d, 65d),
            new DriverExecutionDescriptorProfile(65d, 65d, 65d),
            new DriverMentalDescriptorProfile(65d, 65d, 65d, 65d),
            new DriverSensitivityProfile(0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d, 0.5d));

        var driverModel = new DriverModelRoot(
            new DriverIdentity(driverPageId, driverName, teamId, teamName),
            profileTruth,
            new DriverDynamicState(
                new ConfidenceState(55d, 0d, 50d, 0d),
                new MoraleState(55d, 0d, 55d, 55d),
                new PressureState(45d, 0d, 0d),
                new FormState(50d, 0d),
                new AvailabilityState(10d, 10d)),
            new DriverFamiliarityState(
                new CarFamiliarityState(60d, 60d, 55d),
                new TeamFamiliarityState(60d, 58d, 58d),
                new TrackFamiliarityState(null, 55d, 55d)),
            new DriverRelationshipState(new Dictionary<RelationshipTargetKey, DirectionalRelationshipRecord>()));

        var compound = DriverSimulationNeutralDefaults.BuildNeutralTireCompound();
        return new DriverSimulationFoundation(
            driverModel,
            DriverSimulationNeutralDefaults.BuildBeliefEstimateStateFromTruth(profileTruth),
            tireState ?? DriverSimulationNeutralDefaults.BuildNeutralTireState(compoundId: compound.CompoundId),
            new DriverExternalContextRefs(
                compound,
                vehiclePerformanceState ?? DriverSimulationNeutralDefaults.BuildNeutralVehiclePerformanceState(),
                setupBalanceState ?? DriverSimulationNeutralDefaults.BuildNeutralSetupBalanceState(),
                DriverSimulationNeutralDefaults.BuildNeutralWeatherTrackState(),
                DriverSimulationNeutralDefaults.BuildNeutralSessionContext("Program Test", null, null),
                DriverSimulationNeutralDefaults.BuildNeutralDrivingIntent()));
    }

    private static CarDevelopmentHarness BuildCarDevelopmentHarness(
        string seriesSlug,
        IReadOnlyList<StaffMember> staff)
    {
        var gameId = Guid.NewGuid();
        var session = new GameSession(
            gameId,
            "Development Save",
            1,
            "Formula Test",
            10,
            "Team A",
            new DateOnly(2026, 2, 1),
            2026,
            GameStatus.Active,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            SeasonPhase.InSeason,
            0);

        var carRepository = new InMemoryCarRepository(BuildBaselineParts(session.TeamId, session.CurrentDate));
        var staffRepository = new InMemoryStaffRepository(gameId, session.TeamId, staff);
        var financeService = new TestFinanceService();
        var service = new CarDevelopmentService(
            carRepository,
            staffRepository,
            new StubGameSessionService(session),
            financeService,
            new FixedSeriesSlugResolver(seriesSlug),
            new TechnicalDepartmentEvaluator(),
            new SeriesDevelopmentProfileValidator());

        return new CarDevelopmentHarness(gameId, session, service, carRepository, staffRepository, financeService);
    }

    private static IReadOnlyList<PartSpec> BuildBaselineParts(int teamId, DateOnly currentDate) =>
        [
            BuildPart(teamId, PartCategory.FrontWing, 1, currentDate, 60),
            BuildPart(teamId, PartCategory.RearWing, 1, currentDate, 60),
            BuildPart(teamId, PartCategory.Floor, 1, currentDate, 60),
            BuildPart(teamId, PartCategory.Sidepods, 1, currentDate, 60),
            BuildPart(teamId, PartCategory.Suspension, 1, currentDate, 58),
            BuildPart(teamId, PartCategory.Brakes, 1, currentDate, 58),
            BuildPart(teamId, PartCategory.Steering, 1, currentDate, 58),
            BuildPart(teamId, PartCategory.Chassis, 1, currentDate, 58),
            BuildPart(teamId, PartCategory.PowerUnit, 1, currentDate, 57),
            BuildPart(teamId, PartCategory.Gearbox, 1, currentDate, 57),
            BuildPart(teamId, PartCategory.Cooling, 1, currentDate, 57)
        ];

    private static PartSpec BuildPart(int teamId, PartCategory category, int version, DateOnly introducedDate, int rating)
    {
        var attrs = Enum.GetValues<CarAttribute>().ToDictionary(attr => attr, _ => rating);
        return new PartSpec(
            Guid.NewGuid(),
            teamId,
            category,
            version,
            $"{category} Mk{version}",
            attrs,
            rating,
            introducedDate);
    }

    private static IReadOnlyList<StaffMember> BuildStrongTechnicalDepartment(bool withChiefAero = true)
    {
        var staff = new List<StaffMember>
        {
            BuildStaff("Alex", "Ward", StaffRole.TechnicalDirector, 88, 85, 82, 80, 90, 84, 70),
            BuildStaff("Maya", "Cole", StaffRole.HeadOfVehiclePerformance, 74, 86, 82, 80, 88, 90, 68),
            BuildStaff("Jon", "Rossi", StaffRole.ChiefDesigner, 68, 84, 70, 64, 80, 86, 88),
            BuildStaff("Iris", "Vale", StaffRole.ChiefEngineer, 64, 80, 79, 78, 78, 82, 66)
        };

        if (withChiefAero)
            staff.Add(BuildStaff("Lena", "Hart", StaffRole.ChiefAero, 66, 84, 72, 68, 92, 82, 58));

        return staff;
    }

    private static IReadOnlyList<StaffMember> BuildWeakTechnicalDepartment() =>
        [
            BuildStaff("Pat", "North", StaffRole.TechnicalDirector, 48, 44, 45, 42, 46, 45, 42),
            BuildStaff("Chris", "Lane", StaffRole.HeadOfVehiclePerformance, 40, 46, 44, 43, 45, 47, 39),
            BuildStaff("Sam", "Miller", StaffRole.ChiefDesigner, 39, 44, 36, 34, 38, 46, 42),
            BuildStaff("Jordan", "Pike", StaffRole.ChiefAero, 34, 42, 34, 32, 41, 38, 30),
            BuildStaff("Taylor", "West", StaffRole.ChiefEngineer, 38, 43, 44, 45, 40, 41, 35)
        ];

    private static StaffMember BuildStaff(
        string firstName,
        string lastName,
        StaffRole role,
        int leadership,
        int analysis,
        int discipline,
        int communication,
        int simulation,
        int vehicleDynamics,
        int specialty)
    {
        var core = Enum.GetValues<CoreSkill>().ToDictionary(skill => skill, _ => 40);
        core[CoreSkill.Leadership] = leadership;
        core[CoreSkill.Analysis] = analysis;
        core[CoreSkill.Discipline] = discipline;
        core[CoreSkill.Communication] = communication;
        core[CoreSkill.Creativity] = Math.Max(35, (analysis + specialty) / 2);
        core[CoreSkill.Composure] = Math.Max(35, (discipline + communication) / 2);

        var domain = Enum.GetValues<DomainSkill>().ToDictionary(skill => skill, _ => 35);
        domain[DomainSkill.Simulation] = simulation;
        domain[DomainSkill.VehicleDynamics] = vehicleDynamics;

        switch (role)
        {
            case StaffRole.ChiefAero:
                domain[DomainSkill.Aerodynamics] = specialty;
                break;
            case StaffRole.ChiefDesigner:
                domain[DomainSkill.PowerUnit] = specialty;
                break;
            case StaffRole.ChiefEngineer:
                domain[DomainSkill.Strategy] = specialty;
                break;
            default:
                domain[DomainSkill.Operations] = specialty;
                break;
        }

        return new StaffMember(
            Guid.NewGuid(),
            firstName,
            lastName,
            new DateOnly(1980, 1, 1),
            new Iso2("GB"),
            Gender.Male,
            role,
            new SkillSet(core, domain));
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

    private static WeekendResultOfficializer CreateOfficializer() =>
        new(new ResultScorer(), new ChampionshipRulesValidator());

    private sealed record CarDevelopmentHarness(
        Guid GameId,
        GameSession Session,
        CarDevelopmentService Service,
        InMemoryCarRepository CarRepository,
        InMemoryStaffRepository StaffRepository,
        TestFinanceService FinanceService);

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static async Task<Exception?> RecordExceptionAsync(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static Exception? RecordException(Action action)
    {
        try
        {
            action();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Temp SQLite files can remain locked briefly on Windows; cleanup is best-effort.
        }
    }

    private static string SerializeWeekendResult(RawWeekendOutcome result)
    {
        var qualifying = string.Join("|", result.Sessions
            .Where(s => s.Kind == WeekendSessionResultKind.Grid)
            .SelectMany(s => s.Grid)
            .Select(g =>
            $"{g.DriverName}:{g.GridPosition}:{g.TeamName}"));
        var race = string.Join("|", result.Sessions
            .Where(s => s.Kind == WeekendSessionResultKind.Classification)
            .SelectMany(s => s.Classification)
            .Select(r =>
            $"{r.DriverName}:{r.FinishPosition}:{r.TeamName}:{r.IsClassified}"));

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
        private readonly GameSession? _session;
        private readonly List<OfficialRoundSummary> _rounds = [];

        public StubChampionshipService(GameSession? session = null)
        {
            _session = session;
        }

        public Task<ChampionshipApplyResult> ApplyOfficialRoundResultAsync(Guid gameId, OfficialRoundResult payload, CancellationToken ct = default)
        {
            var previousSnapshot = GetSnapshotAsync(gameId, ct).GetAwaiter().GetResult();
            _rounds.Add(new OfficialRoundSummary(
                payload.Round,
                payload.RaceId,
                payload.RaceName,
                payload.Status,
                payload.ResultVersion,
                DateTimeOffset.UtcNow));

            if (_session is not null && payload.Round > _session.CurrentRound)
                _session.CompleteRound(payload.Round);

            var updatedSnapshot = GetSnapshotAsync(gameId, ct).GetAwaiter().GetResult();
            return Task.FromResult(new ChampionshipApplyResult(
                new OfficialRoundSummary(
                    payload.Round,
                    payload.RaceId,
                    payload.RaceName,
                    payload.Status,
                    payload.ResultVersion,
                    DateTimeOffset.UtcNow),
                previousSnapshot,
                updatedSnapshot,
                payload.DriverResults.Select(result => new DriverStandingDelta(
                    result.DriverPageId,
                    result.DriverName,
                    0,
                    0,
                    0m,
                    result.PointsAwarded,
                    result.PointsAwarded)).ToList(),
                payload.TeamResults.Select(result => new TeamStandingDelta(
                    result.TeamId,
                    result.TeamName,
                    0,
                    0,
                    0m,
                    result.PointsAwarded,
                    result.PointsAwarded)).ToList()));
        }

        public Task FinalizeSeasonAsync(Guid gameId, CancellationToken ct = default) => Task.CompletedTask;

        public Task<ChampionshipSeasonSummary> GetSeasonSummaryAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult(new ChampionshipSeasonSummary(
                2026,
                ChampionshipSeasonStatus.Completed,
                false,
                1,
                _rounds.Count,
                null,
                null,
                [],
                [],
                _rounds));

        public Task<ChampionshipSnapshot> GetSnapshotAsync(Guid gameId, CancellationToken ct = default)
        {
            var currentRound = _session?.CurrentRound ?? _rounds.LastOrDefault()?.Round ?? 0;
            var totalRounds = 2;
            var completed = _rounds.Select(r => r.Round).OrderBy(r => r).ToList();
            var remaining = Math.Max(totalRounds - completed.Count, 0);

            return Task.FromResult(new ChampionshipSnapshot(
                2026,
                completed.Count == 0 ? ChampionshipSeasonStatus.NotStarted : ChampionshipSeasonStatus.InProgress,
                currentRound,
                completed.Count,
                totalRounds,
                remaining,
                remaining > 0 ? currentRound + 1 : null,
                remaining == 0,
                false,
                completed,
                _rounds,
                _rounds.LastOrDefault(),
                [],
                []));
        }
    }

    private sealed class StubRulesResolver : IChampionshipRulesResolver
    {
        public Task<ResolvedRoundRules?> ResolveAsync(int seriesId, int seasonYear, int round, CancellationToken ct = default)
        {
            var rules = new ResolvedRoundRules(
                "test-profile",
                SeriesSlug.F1,
                seasonYear,
                round,
                "standard",
                new WeekendFormat("standard", "Standard",
                [
                    new SessionDefinition(GrandPrixTycoon.Domain.ChampionshipRules.SessionType.Qualifying, "Qualifying", false, null),
                    new SessionDefinition(GrandPrixTycoon.Domain.ChampionshipRules.SessionType.FeatureRace, "Race", true, "feature")
                ]),
                new Dictionary<GrandPrixTycoon.Domain.ChampionshipRules.SessionType, ScoringProfile>
                {
                    [GrandPrixTycoon.Domain.ChampionshipRules.SessionType.FeatureRace] = new("feature", "Feature", [25m, 0m])
                },
                new HashSet<GrandPrixTycoon.Domain.ChampionshipRules.SessionType> { GrandPrixTycoon.Domain.ChampionshipRules.SessionType.FeatureRace },
                TeamPointsPolicy.SumAllDrivers,
                SupportsAmendments: false);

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

    private sealed class StubSeriesSlugResolver : ISeriesSlugResolver
    {
        public Task<string?> ResolveSlugAsync(int seriesId, CancellationToken ct = default) =>
            Task.FromResult<string?>(SeriesSlug.F1);
    }

    private sealed class FixedSeriesSlugResolver(string slug) : ISeriesSlugResolver
    {
        public Task<string?> ResolveSlugAsync(int seriesId, CancellationToken ct = default) =>
            Task.FromResult<string?>(slug);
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
            return Task.FromResult(new FinanceAdvanceSummary(
                1_000_000m,
                "$1.0M",
                1_000_000m + netChange,
                "$1.1M",
                netChange,
                netChange.ToString("0"),
                Health,
                Health is FinancialHealth.Critical or FinancialHealth.Failed,
                Health == FinancialHealth.Failed,
                Health == FinancialHealth.Failed ? "Operations failed." : null,
                []));
        }

        public Task<RaceWeekendFinanceEffect> ProcessRaceWeekendAsync(Guid gameId, RaceWeekendFinanceRequest request, CancellationToken ct = default) =>
            Task.FromResult(new RaceWeekendFinanceEffect(
                request.Round,
                request.RaceId,
                request.EventDate,
                2,
                -50_000m,
                "-$50K",
                1_000_000m,
                "$1.0M",
                950_000m,
                "$950K",
                Health,
                Health is FinancialHealth.Critical or FinancialHealth.Failed,
                Health == FinancialHealth.Failed,
                Health == FinancialHealth.Failed ? "Operations failed." : null,
                []));

        public Task EnsureCanCommitAsync(Guid gameId, decimal requiredAmount, string actionLabel, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task SyncContractSalaryObligationAsync(Guid gameId, Contract contract, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task RemoveContractSalaryObligationAsync(Guid gameId, Contract contract, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task RecordTransactionAsync(
            Guid gameId,
            int teamId,
            decimal amount,
            TransactionCategory category,
            string description,
            DateOnly? effectiveDate = null,
            string? referenceId = null,
            CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class TestFinanceService : IFinanceService
    {
        public decimal Treasury { get; set; } = 10_000_000m;
        public decimal CommittedDevelopmentSpend { get; private set; }
        public List<decimal> RecordedTransactions { get; } = [];

        public Task<FinanceSummaryVm> GetSummaryAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<FinanceSnapshotVm> GetSnapshotAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult(new FinanceSnapshotVm(
                Treasury,
                $"${Treasury / 1_000_000m:0.0}M",
                FinancialHealth.Healthy,
                0m,
                "$0",
                CommittedDevelopmentSpend,
                $"${CommittedDevelopmentSpend / 1_000_000m:0.0}M",
                false,
                false,
                null));

        public Task<FinancePageViewModel> GetFinancePageAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<FinanceAdvanceSummary> ProcessCheckpointAsync(Guid gameId, DateOnly previousDate, TimeCheckpoint checkpoint, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<RaceWeekendFinanceEffect> ProcessRaceWeekendAsync(Guid gameId, RaceWeekendFinanceRequest request, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task EnsureCanCommitAsync(Guid gameId, decimal requiredAmount, string actionLabel, CancellationToken ct = default)
        {
            if (Treasury < requiredAmount)
                throw new InvalidOperationException($"Not enough treasury for {actionLabel}.");

            return Task.CompletedTask;
        }

        public Task SyncContractSalaryObligationAsync(Guid gameId, Contract contract, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task RemoveContractSalaryObligationAsync(Guid gameId, Contract contract, CancellationToken ct = default) =>
            Task.CompletedTask;

        public Task RecordTransactionAsync(
            Guid gameId,
            int teamId,
            decimal amount,
            TransactionCategory category,
            string description,
            DateOnly? effectiveDate = null,
            string? referenceId = null,
            CancellationToken ct = default)
        {
            Treasury += amount;
            RecordedTransactions.Add(amount);
            if (category == TransactionCategory.DevelopmentSpending && amount < 0)
                CommittedDevelopmentSpend += Math.Abs(amount);

            return Task.CompletedTask;
        }
    }

    private sealed class StubDevelopmentProcessor : IDevelopmentTimeProcessor
    {
        private readonly IReadOnlyList<CompletedProjectAdvanceItem> _items;

        public StubDevelopmentProcessor(IReadOnlyList<CompletedProjectAdvanceItem> items) => _items = items;

        public Task<IReadOnlyList<CompletedProjectAdvanceItem>> ProcessCheckpointAsync(Guid gameId, DateOnly previousDate, TimeCheckpoint checkpoint, CancellationToken ct = default) =>
            Task.FromResult(checkpoint.Type == TimeCheckpointType.ProjectCompletion ? _items : (IReadOnlyList<CompletedProjectAdvanceItem>)[]);
    }

    private sealed class ThrowingDevelopmentProcessor : IDevelopmentTimeProcessor
    {
        public Task<IReadOnlyList<CompletedProjectAdvanceItem>> ProcessCheckpointAsync(Guid gameId, DateOnly previousDate, TimeCheckpoint checkpoint, CancellationToken ct = default)
        {
            if (checkpoint.Type == TimeCheckpointType.ProjectCompletion)
                throw new InvalidOperationException("Development checkpoint write failed.");

            return Task.FromResult<IReadOnlyList<CompletedProjectAdvanceItem>>([]);
        }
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

    private sealed class InMemoryCarRepository : ICarRepository
    {
        private readonly List<PartSpec> _parts;
        private readonly List<DevelopmentProject> _projects = [];

        public InMemoryCarRepository(IReadOnlyList<PartSpec> parts) => _parts = parts.ToList();

        public Task<IReadOnlyList<PartSpec>> GetPartsForTeamAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>(_parts
                .Where(p => p.TeamId == teamId)
                .GroupBy(p => p.Category)
                .Select(g => g.OrderByDescending(x => x.Version).First())
                .ToList());

        public Task<IReadOnlyList<PartSpec>> GetPartHistoryForTeamAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>(_parts.Where(p => p.TeamId == teamId).ToList());

        public Task<IReadOnlyList<PartSpec>> GetAllPartsAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PartSpec>>(_parts.ToList());

        public Task AddPartAsync(Guid gameId, PartSpec part, CancellationToken ct = default)
        {
            _parts.Add(part);
            return Task.CompletedTask;
        }

        public Task UpdatePartAsync(Guid gameId, PartSpec part, CancellationToken ct = default)
        {
            var index = _parts.FindIndex(x => x.Id == part.Id);
            if (index >= 0)
                _parts[index] = part;
            else
                _parts.Add(part);

            return Task.CompletedTask;
        }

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

        public Task AddProjectAsync(Guid gameId, DevelopmentProject project, CancellationToken ct = default)
        {
            _projects.Add(project);
            return Task.CompletedTask;
        }

        public Task UpdateProjectAsync(Guid gameId, DevelopmentProject project, CancellationToken ct = default)
        {
            var index = _projects.FindIndex(x => x.Id == project.Id);
            if (index >= 0)
                _projects[index] = project;
            else
                _projects.Add(project);

            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryStaffRepository : IStaffRepository
    {
        private readonly Dictionary<Guid, (int TeamId, StaffMember Staff)> _staffById = [];

        public InMemoryStaffRepository(Guid gameId, int teamId, IReadOnlyList<StaffMember> staff)
        {
            SetTeamStaff(gameId, teamId, staff);
        }

        public void SetTeamStaff(Guid gameId, int teamId, IReadOnlyList<StaffMember> staff)
        {
            var existingIds = _staffById
                .Where(x => x.Value.TeamId == teamId)
                .Select(x => x.Key)
                .ToList();

            foreach (var id in existingIds)
                _staffById.Remove(id);

            foreach (var member in staff)
                _staffById[member.Id] = (teamId, member);
        }

        public Task<StaffMember?> GetByIdAsync(Guid gameId, Guid staffId, CancellationToken ct = default) =>
            Task.FromResult(_staffById.TryGetValue(staffId, out var entry) ? entry.Staff : null);

        public Task<IReadOnlyList<StaffMember>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<StaffMember>>(_staffById.Values.Where(x => x.TeamId == teamId).Select(x => x.Staff).ToList());

        public Task<IReadOnlyList<StaffMember>> GetUnassignedAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<StaffMember>>(_staffById.Values.Where(x => x.TeamId <= 0).Select(x => x.Staff).ToList());

        public Task AddAsync(Guid gameId, int teamId, StaffMember staff, CancellationToken ct = default)
        {
            _staffById[staff.Id] = (teamId, staff);
            return Task.CompletedTask;
        }

        public Task UpdateTeamIdAsync(Guid gameId, Guid staffId, int newTeamId, CancellationToken ct = default)
        {
            if (_staffById.TryGetValue(staffId, out var entry))
                _staffById[staffId] = (newTeamId, entry.Staff);

            return Task.CompletedTask;
        }

        public Task DeleteAsync(Guid gameId, Guid staffId, CancellationToken ct = default)
        {
            _staffById.Remove(staffId);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<StaffMember>> GetAllAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<StaffMember>>(_staffById.Values.Select(x => x.Staff).ToList());
    }

    private sealed class InMemoryFinanceRepository : IFinanceRepository
    {
        private readonly Dictionary<int, TeamFinanceState> _states = [];
        private readonly Dictionary<int, List<FinancialTransaction>> _transactions = [];
        private readonly Dictionary<int, List<RecurringObligation>> _obligations = [];

        public Task<TeamFinanceState?> GetStateAsync(Guid gameId, int teamId, CancellationToken ct = default) =>
            Task.FromResult(_states.TryGetValue(teamId, out var state) ? state : null);

        public Task<IReadOnlyList<TeamFinanceState>> GetAllStatesAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<TeamFinanceState>>(_states.Values.ToList());

        public Task UpsertStateAsync(Guid gameId, TeamFinanceState state, CancellationToken ct = default)
        {
            _states[state.TeamId] = state;
            return Task.CompletedTask;
        }

        public Task AddTransactionAsync(Guid gameId, FinancialTransaction tx, CancellationToken ct = default)
        {
            if (!_transactions.TryGetValue(tx.TeamId, out var items))
            {
                items = [];
                _transactions[tx.TeamId] = items;
            }

            items.Add(tx);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<FinancialTransaction>> GetTransactionsAsync(Guid gameId, int teamId, int? limit = null, CancellationToken ct = default)
        {
            var items = _transactions.TryGetValue(teamId, out var existing)
                ? existing.OrderByDescending(t => t.Date).ToList()
                : [];
            if (limit.HasValue)
                items = items.Take(limit.Value).ToList();

            return Task.FromResult<IReadOnlyList<FinancialTransaction>>(items);
        }

        public Task<bool> ExistsTransactionAsync(Guid gameId, int teamId, TransactionCategory category, string referenceId, CancellationToken ct = default) =>
            Task.FromResult(_transactions.TryGetValue(teamId, out var items) &&
                items.Any(t => t.Category == category && t.ReferenceId == referenceId));

        public Task AddObligationAsync(Guid gameId, RecurringObligation obligation, CancellationToken ct = default)
        {
            if (!_obligations.TryGetValue(obligation.TeamId, out var items))
            {
                items = [];
                _obligations[obligation.TeamId] = items;
            }

            items.Add(obligation);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<RecurringObligation>> GetActiveObligationsAsync(Guid gameId, int teamId, CancellationToken ct = default)
        {
            var items = _obligations.TryGetValue(teamId, out var existing)
                ? existing.Where(o => o.IsActive).ToList()
                : [];
            return Task.FromResult<IReadOnlyList<RecurringObligation>>(items);
        }

        public Task<RecurringObligation?> GetObligationByReferenceAsync(Guid gameId, int teamId, string referenceId, CancellationToken ct = default)
        {
            var item = _obligations.TryGetValue(teamId, out var existing)
                ? existing.FirstOrDefault(o => string.Equals(o.ReferenceId, referenceId, StringComparison.OrdinalIgnoreCase))
                : null;
            return Task.FromResult(item);
        }

        public Task UpdateObligationAsync(Guid gameId, RecurringObligation obligation, CancellationToken ct = default)
        {
            if (!_obligations.TryGetValue(obligation.TeamId, out var items))
            {
                items = [];
                _obligations[obligation.TeamId] = items;
            }

            var index = items.FindIndex(o => o.Id == obligation.Id);
            if (index >= 0)
                items[index] = obligation;
            else
                items.Add(obligation);

            return Task.CompletedTask;
        }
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

    private sealed class StubDriverInsightService : IDriverInsightService
    {
        public Task<WeekendDriverDebrief?> PublishWeekendInsightsAsync(Guid gameId, int teamId, WeekendDriverDebrief? debrief, CancellationToken ct = default) =>
            Task.FromResult(debrief);

        public Task<TeamDriverInsightsVm> GetTeamInsightsAsync(Guid gameId, CancellationToken ct = default) =>
            Task.FromResult(new TeamDriverInsightsVm([]));
    }

    private sealed class InMemoryDriverStep8StateRepository : IDriverStep8StateRepository
    {
        private readonly Dictionary<(Guid GameId, int ObserverOrganizationId, long DriverPageId), PersistedDriverObservabilitySnapshot> _observability = [];
        private readonly Dictionary<(Guid GameId, long DriverPageId), PersistedDriverDynamicStateSnapshot> _dynamic = [];

        public Task<PersistedDriverObservabilitySnapshot?> GetObservabilityStateAsync(Guid gameId, int observerOrganizationId, long driverPageId, CancellationToken ct = default) =>
            Task.FromResult(_observability.TryGetValue((gameId, observerOrganizationId, driverPageId), out var snapshot) ? snapshot : null);

        public Task<IReadOnlyList<PersistedDriverObservabilitySnapshot>> GetObservabilityStatesAsync(Guid gameId, int observerOrganizationId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PersistedDriverObservabilitySnapshot>>(
                _observability
                    .Where(pair => pair.Key.GameId == gameId && pair.Key.ObserverOrganizationId == observerOrganizationId)
                    .Select(pair => pair.Value)
                    .ToList());

        public Task UpsertObservabilityStateAsync(Guid gameId, PersistedDriverObservabilitySnapshot snapshot, CancellationToken ct = default)
        {
            _observability[(gameId, snapshot.ObserverOrganizationId, snapshot.DriverPageId)] = snapshot;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot>> GetDynamicStatesAsync(Guid gameId, IReadOnlyCollection<long> driverPageIds, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyDictionary<long, PersistedDriverDynamicStateSnapshot>>(
                _dynamic
                    .Where(pair => pair.Key.GameId == gameId && driverPageIds.Contains(pair.Key.DriverPageId))
                    .ToDictionary(pair => pair.Key.DriverPageId, pair => pair.Value));

        public Task UpsertDynamicStatesAsync(Guid gameId, IReadOnlyCollection<PersistedDriverDynamicStateSnapshot> snapshots, CancellationToken ct = default)
        {
            foreach (var snapshot in snapshots)
            {
                _dynamic[(gameId, snapshot.DriverPageId)] = snapshot;
            }

            return Task.CompletedTask;
        }
    }

    private sealed class StubTimeProgressionService : ITimeProgressionService
    {
        public int AdvanceAfterRaceWeekendCalls { get; private set; }
        public int LastAdvancedRound { get; private set; }
        public DateOnly LastAdvancedRaceDate { get; private set; }

        public Task<AdvanceResult?> AdvanceAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<RaceWeekendPreparationResult> PrepareRaceWeekendAsync(Guid gameId, int round, CancellationToken ct = default) =>
            Task.FromResult(new RaceWeekendPreparationResult(
                round,
                100 + round,
                $"Round {round}",
                new DateOnly(2026, 5, 10),
                null,
                true));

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
                new FinanceAdvanceSummary(
                    1_000_000m,
                    "$1.0M",
                    1_000_000m,
                    "$1.0M",
                    0m,
                    "0",
                    FinancialHealth.Healthy,
                    false,
                    false,
                    null,
                    []),
                [],
                [],
                [],
                false,
                false));
        }

        public Task<SeasonProgressInfo> GetProgressAsync(Guid gameId, CancellationToken ct = default) =>
            throw new NotSupportedException();
    }

    private sealed class InMemoryCompletionRepository : IRaceWeekendCompletionRepository
    {
        private readonly Dictionary<int, RaceWeekendCompletionState> _states = [];

        public Task<RaceWeekendCompletionState?> GetAsync(Guid gameId, int round, CancellationToken ct = default) =>
            Task.FromResult(_states.TryGetValue(round, out var state) ? state : null);

        public Task UpsertAsync(Guid gameId, RaceWeekendCompletionState state, CancellationToken ct = default)
        {
            _states[state.Round] = state;
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryTimeProgressionWorkflowRepository : ITimeProgressionWorkflowRepository
    {
        private readonly Dictionary<string, TimeProgressionWorkflowState> _states = new(StringComparer.Ordinal);

        public Task<TimeProgressionWorkflowState?> GetAsync(Guid gameId, string workflowKey, CancellationToken ct = default) =>
            Task.FromResult(_states.TryGetValue(workflowKey, out var state) ? state : null);

        public Task UpsertAsync(Guid gameId, TimeProgressionWorkflowState state, CancellationToken ct = default)
        {
            _states[state.WorkflowKey] = state;
            return Task.CompletedTask;
        }
    }
}
