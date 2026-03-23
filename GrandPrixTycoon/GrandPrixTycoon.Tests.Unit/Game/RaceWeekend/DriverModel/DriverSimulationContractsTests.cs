using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverSimulationContractsTests
{
    [Fact]
    public void FoundationContracts_InstantiateWithSeparatedOwnership()
    {
        var foundation = DriverSimulationTestData.CreateFoundation();
        var updatedBelief = foundation with
        {
            PlayerBeliefState = foundation.PlayerBeliefState with
            {
                EstimatedEntryExecution = foundation.PlayerBeliefState.EstimatedEntryExecution - 7d
            }
        };

        var neutralDerivedOutputs = new DriverDerivedOutputs(
            new PhaseExecutionOutputs(60d, 61d, 62d, 63d),
            new MistakeExposureOutputs(0.05d, 0.05d, 0.05d, 0.05d, 0.02d, 0.02d, 0.02d, 0.02d),
            new TireInteractionOutputs(0.5d, 0.5d, 0.5d, 1.0d),
            new BalanceInteractionOutputs(1.0d, 1.0d, 1.0d),
            new RacecraftBaseOutputs(55d, 55d, 55d, 55d, 55d, 55d));

        Assert.NotNull(foundation.Driver);
        Assert.NotNull(foundation.PlayerBeliefState);
        Assert.NotNull(foundation.TireState);
        Assert.NotNull(foundation.ExternalContextRefs);
        Assert.Equal(foundation.Driver.ProfileTruth, updatedBelief.Driver.ProfileTruth);
        Assert.NotEqual(
            updatedBelief.PlayerBeliefState.EstimatedEntryExecution,
            updatedBelief.Driver.ProfileTruth.PaceProfile.EntryExecutionBaseline);
        Assert.Equal(60d, neutralDerivedOutputs.PhaseExecution.EntryExecutionQuality);
        Assert.Equal(68d, foundation.Driver.ProfileTruth.PaceProfile.EntryExecutionBaseline);
    }

    [Fact]
    public void DriverTruthContracts_DoNotExposeForbiddenPersistentWetOrRacecraftStats()
    {
        var truthPropertyNames =
            typeof(DriverProfileTruth).GetProperties().Select(x => x.Name)
            .Concat(typeof(DriverPaceProfile).GetProperties().Select(x => x.Name))
            .Concat(typeof(DriverExecutionDescriptorProfile).GetProperties().Select(x => x.Name))
            .Concat(typeof(DriverMentalDescriptorProfile).GetProperties().Select(x => x.Name))
            .Concat(typeof(DriverSensitivityProfile).GetProperties().Select(x => x.Name))
            .Concat(typeof(DriverDynamicState).GetProperties().Select(x => x.Name))
            .ToList();

        Assert.DoesNotContain(truthPropertyNames, name => name.Contains("WetSkill", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(truthPropertyNames, name => name.Contains("Overtake", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(truthPropertyNames, name => name.Contains("Defense", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(truthPropertyNames, name => name.Contains("Traffic", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(truthPropertyNames, name => name.Contains("Start", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DriverTruthContracts_DoNotStoreWeekendWeatherTruthContainers()
    {
        var truthPropertyNames =
            typeof(DriverModelRoot).GetProperties().Select(x => x.Name)
            .Concat(typeof(DriverProfileTruth).GetProperties().Select(x => x.Name))
            .Concat(typeof(DriverDynamicState).GetProperties().Select(x => x.Name))
            .Concat(typeof(DriverFamiliarityState).GetProperties().Select(x => x.Name))
            .Concat(typeof(DriverRelationshipState).GetProperties().Select(x => x.Name))
            .ToList();

        Assert.DoesNotContain(truthPropertyNames, name => name.Contains(nameof(WeekendWeatherTruth), StringComparison.Ordinal));
        Assert.DoesNotContain(truthPropertyNames, name => name.Contains(nameof(SessionWeatherTruth), StringComparison.Ordinal));
    }

    [Fact]
    public void PublicBridgeContracts_RemainStable()
    {
        Assert.Equal(
            ["SeriesSlug", "SeriesProfile", "TrackProfile", "Entrants"],
            typeof(SimulationBridgeResult).GetProperties().Select(x => x.Name).ToArray());
        Assert.Equal(
            ["Entrant", "BaseCarAttributes", "EffectivePerformance", "Modifiers", "SessionPace", "Explanation"],
            typeof(EntrantEventPerformanceProfile).GetProperties().Select(x => x.Name).ToArray());
    }
}

internal static class DriverSimulationTestData
{
    public static DriverSimulationFoundation CreateFoundation(
        long driverPageId = 44,
        string driverName = "Test Driver",
        int teamId = 12,
        string teamName = "Test Team")
    {
        var profileTruth = new DriverProfileTruth(
            new DriverPaceProfile(68d, 66d, 67d, 69d),
            new DriverExecutionDescriptorProfile(64d, 63d, 62d),
            new DriverMentalDescriptorProfile(65d, 64d, 61d, 63d),
            new DriverSensitivityProfile(0.40d, 0.42d, 0.41d, 0.50d, 0.50d, 0.55d, 0.45d));

        return new DriverSimulationFoundation(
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
                    [new RelationshipTargetKey($"{teamId}:engineer", RelationshipTargetRole.RaceEngineer, "test")] =
                        new(55d, 55d, 55d, 55d, 0d, 55d, 55d)
                })),
            DriverSimulationPlaceholderDefaults.BuildBeliefStateFromTruth(profileTruth) with
            {
                EstimatedEntryExecution = 63d
            },
            DriverSimulationPlaceholderDefaults.BuildNeutralTireState(compoundId: "test-compound"),
            new DriverExternalContextRefs(
                DriverSimulationPlaceholderDefaults.BuildNeutralTireCompound("test-compound"),
                DriverSimulationPlaceholderDefaults.BuildNeutralVehiclePerformanceState(),
                DriverSimulationPlaceholderDefaults.BuildNeutralSetupBalanceState(),
                DriverSimulationPlaceholderDefaults.BuildNeutralWeatherTrackState(),
                DriverSimulationPlaceholderDefaults.BuildNeutralSessionContext("Unit Test", 14, "Silverstone"),
                DriverSimulationPlaceholderDefaults.BuildNeutralDrivingIntent()));
    }

    public static SimulationEntrant CreateEntrant(
        long driverPageId = 44,
        string driverName = "Test Driver",
        int teamId = 12,
        string teamName = "Test Team") =>
        new(
            driverPageId,
            driverName,
            teamId,
            teamName,
            EntryId: teamId,
            CreateSnapshot(teamId),
            CreateFoundation(driverPageId, driverName, teamId, teamName));

    public static EntryDriverInfo CreateDriverInfo(
        long driverPageId = 44,
        string driverName = "Test Driver",
        string? position = "Driver") =>
        new(driverPageId, driverName, position);

    public static EntryWithDrivers CreateEntry(
        int entryId = 12,
        int? teamId = 12,
        string teamName = "Test Team",
        params EntryDriverInfo[] drivers) =>
        new(
            entryId,
            CarNumber: "12",
            teamId,
            teamName,
            drivers.Length == 0 ? [CreateDriverInfo()] : drivers);

    public static RaceWeekendContext CreateWeekend(params EntryWithDrivers[] entries) =>
        new(
            SeriesId: 1,
            Round: 1,
            RaceId: 100,
            TrackId: 14,
            RaceName: "British Grand Prix",
            TrackName: "Silverstone",
            Country: "United Kingdom",
            Locality: "Silverstone",
            RaceDate: new DateOnly(2026, 7, 5),
            Entries: entries.Length == 0 ? [] : entries);

    public static DriverMinisectorExecutionRequest CreateRequest(
        SimulationEntrant? entrant = null,
        MinisectorDefinition? minisector = null,
        LapContext? lapContext = null,
        int minisectorIndex = 0,
        DriverEventTriggerType requestedTriggerType = DriverEventTriggerType.None,
        RacecraftEventContext? eventContext = null,
        MentalCadenceContext? mentalCadenceContext = null) =>
        new(
            entrant ?? CreateEntrant(),
            CreateSeriesProfile(),
            minisector ?? CreateTrackProfile().Minisectors[0],
            lapContext ?? new LapContext(1, FuelMassKg: 0d, TrafficDensity: 0d),
            MinisectorIndex: minisectorIndex,
            BaseSeed: 12345,
            MinisectorLengthMeters: 250d,
            NominalDeltaTimeSeconds: 4.5d,
            RequestedTriggerType: requestedTriggerType,
            EventContext: eventContext,
            MentalCadenceContext: mentalCadenceContext);

    public static RaceWeekendSimulationContext CreateContext(params SimulationEntrant[] entrants) =>
        CreateContext(entrants, weekendWeatherTruth: null);

    public static RaceWeekendSimulationContext CreateContext(
        SimulationEntrant[]? entrants,
        WeekendWeatherTruth? weekendWeatherTruth)
    {
        var weekend = CreateWeekend();

        return new RaceWeekendSimulationContext(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            weekend,
            "f1",
            CreateTrackProfile(),
            CreateSeriesProfile(),
            entrants ?? [],
            BaseSeed: 12345,
            weekendWeatherTruth);
    }

    public static TrackDemandProfile CreateTrackProfile() =>
        new(
            "Unit Test Track",
            [
                new MinisectorDefinition(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.4d, 0.08d, 0.05d, 0.04d),
                new MinisectorDefinition(MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.3d, 0.07d, 0.04d, 0.02d),
                new MinisectorDefinition(MinisectorPhase.Straight, MinisectorSpeedClass.High, 0.3d, 0.03d, 0.05d, 0.10d)
            ],
            [
                new TrackDemandSummary("Medium-Speed", 0.7d),
                new TrackDemandSummary("High-Speed", 0.3d)
            ]);

    public static SeriesSimulationProfile CreateSeriesProfile() =>
        new(
            "f1",
            IsSpecSeries: false,
            UsesEnergyDeployment: true,
            HardwareDifferentiationFactor: 1.0,
            SetupInfluence: 0.7,
            TireInfluence: 0.8,
            ReliabilityInfluence: 0.9,
            SpecPerformanceCompression: 1.0,
            DeratingRiskScale: 1.0,
            FailureRiskScale: 1.0);

    public static RacecraftEventContext CreateEventContext(
        DriverEventTriggerType triggerType,
        RacecraftEventType? eventType = null,
        double relativePaceDelta = 0.18d,
        double overlapFraction = 0.55d,
        double congestionSeverity = 0.18d,
        double issueSeverity = 0d,
        double opponentIssueSeverity = 0d,
        bool brakingOpportunity = true,
        bool tractionOpportunity = false,
        bool sideBySide = false,
        bool visibilityCompromised = false)
    {
        return new RacecraftEventContext(
            EventType: eventType ?? triggerType switch
            {
                DriverEventTriggerType.OvertakeAttempt => RacecraftEventType.OvertakeAttempt,
                DriverEventTriggerType.DefenseResponse => RacecraftEventType.DefensiveResponse,
                DriverEventTriggerType.StartSequence => RacecraftEventType.StartLaunch,
                DriverEventTriggerType.RestartSequence => RacecraftEventType.RestartLaunch,
                DriverEventTriggerType.IssueManagement => RacecraftEventType.IssueManagementIntervention,
                _ => RacecraftEventType.TrafficInteraction
            },
            TriggerPoint: triggerType switch
            {
                DriverEventTriggerType.StartSequence => RacecraftEventTriggerPoint.StartPhase,
                DriverEventTriggerType.RestartSequence => RacecraftEventTriggerPoint.RestartPhase,
                DriverEventTriggerType.IssueManagement => RacecraftEventTriggerPoint.IssueTriggered,
                _ => RacecraftEventTriggerPoint.InMinisectorWindow
            },
            DriverEventTriggerType: triggerType,
            IsAuthorized: true,
            RaceOrderContext: new RaceOrderContext(
                ActorPosition: 6,
                OpponentPosition: 5,
                GapToOpponentSeconds: 0.42d,
                GapFrontSeconds: 0.42d,
                GapBackSeconds: 0.58d,
                SameLapBattle: true,
                BlueFlagContext: false,
                SafetyCarOrRestartContext: triggerType == DriverEventTriggerType.RestartSequence,
                DrsOrEquivalentAssistAvailable: triggerType == DriverEventTriggerType.OvertakeAttempt),
            LocalBattleContext: new LocalBattleContext(
                RelativePaceDelta: relativePaceDelta,
                OverlapFraction: overlapFraction,
                ApproachDeltaSpeedKph: Math.Clamp(relativePaceDelta * 12d, -8d, 16d),
                DirtyAirSeverity: 0.18d,
                SlipstreamAssistFactor: triggerType == DriverEventTriggerType.OvertakeAttempt ? 0.28d : 0.08d,
                LineCommitmentPressure: 0.34d,
                OffLineRequirementSeverity: 0.20d,
                CongestionSeverity: congestionSeverity,
                OpponentAttackQuality: 0.58d,
                OpponentDefenseQuality: 0.60d,
                OpponentStabilityQuality: 0.57d,
                OpponentIssuePressure: opponentIssueSeverity,
                SideBySideState: sideBySide,
                BrakingZoneOpportunity: brakingOpportunity,
                TractionZoneOpportunity: tractionOpportunity,
                VisibilityCompromised: visibilityCompromised),
            ActorIssueManagementContext: new CarIssueManagementContext(
                ActiveIssueManagement: issueSeverity > 0d,
                IssueSeverity: issueSeverity,
                AllowedRiskBudgetFraction: Math.Clamp(1d - (issueSeverity * 0.60d), 0.12d, 1d),
                RequiredConservatismFraction: Math.Clamp(issueSeverity * 0.58d, 0d, 1d),
                PowerLimitationFraction: issueSeverity * 0.24d,
                BrakingLimitationFraction: issueSeverity * 0.28d,
                StabilityPenaltyFraction: issueSeverity * 0.22d),
            OpponentIssueManagementContext: new CarIssueManagementContext(
                ActiveIssueManagement: opponentIssueSeverity > 0d,
                IssueSeverity: opponentIssueSeverity,
                AllowedRiskBudgetFraction: Math.Clamp(1d - (opponentIssueSeverity * 0.60d), 0.12d, 1d),
                RequiredConservatismFraction: Math.Clamp(opponentIssueSeverity * 0.58d, 0d, 1d),
                PowerLimitationFraction: opponentIssueSeverity * 0.24d,
                BrakingLimitationFraction: opponentIssueSeverity * 0.28d,
                StabilityPenaltyFraction: opponentIssueSeverity * 0.22d),
            ContinuityContext: new RacecraftContinuityContext(
                ContestedOrderPersists: sideBySide,
                OngoingAttackWindow: triggerType is DriverEventTriggerType.OvertakeAttempt or DriverEventTriggerType.StartSequence or DriverEventTriggerType.RestartSequence,
                OngoingDefenseWindow: triggerType == DriverEventTriggerType.DefenseResponse,
                SideBySideCarryover: sideBySide,
                BattleIntensityCarryover: overlapFraction * 0.5d,
                TrafficPressureCarryover: congestionSeverity * 0.6d,
                IssueManagementPressureCarryover: issueSeverity * 0.7d,
                OpponentLockStrength: overlapFraction * 0.5d,
                ConsecutiveBattleSamples: sideBySide ? 2 : 0,
                ConsecutiveTrafficSamples: congestionSeverity >= 0.25d ? 2 : 0));
    }

    public static CarSnapshot CreateSnapshot(
        int teamId = 12,
        int setupWindow = 64,
        int tireManagement = 63,
        int reliability = 62,
        int powerOutput = 67,
        int dragEfficiency = 66,
        int entryStability = 65,
        int mediumSpeedCornering = 64,
        int highSpeedCornering = 66)
    {
        var attributes = Enum.GetValues<CarAttribute>().ToDictionary(attr => attr, _ => 60);
        attributes[CarAttribute.SetupWindow] = setupWindow;
        attributes[CarAttribute.TireManagement] = tireManagement;
        attributes[CarAttribute.Reliability] = reliability;
        attributes[CarAttribute.PowerOutput] = powerOutput;
        attributes[CarAttribute.DragEfficiency] = dragEfficiency;
        attributes[CarAttribute.EntryStability] = entryStability;
        attributes[CarAttribute.MediumSpeedCornering] = mediumSpeedCornering;
        attributes[CarAttribute.HighSpeedCornering] = highSpeedCornering;
        return new CarSnapshot(teamId, attributes, reliability, reliability, []);
    }
}
