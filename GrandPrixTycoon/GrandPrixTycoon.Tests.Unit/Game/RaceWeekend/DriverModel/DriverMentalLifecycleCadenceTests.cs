using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverMentalLifecycleCadenceTests
{
    private readonly DriverSimulationPipeline _pipeline = new();

    [Fact]
    public void Coordinator_AccumulatesLapSignalsAndCommitsAtLapBoundary()
    {
        var entrant = CreateCadenceEntrant();
        var coordinator = new DriverMentalLifecycleCoordinator("Qualifying", SessionDrivingMode.Qualifying, sessionSequence: 1);
        var currentEntrant = entrant;
        var results = new List<DriverMinisectorExecutionResult>();
        var trackProfile = DriverSimulationTestData.CreateTrackProfile();

        foreach (var (minisector, index) in trackProfile.Minisectors.Select((value, index) => (value, index)))
        {
            var triggerType = index switch
            {
                0 => DriverEventTriggerType.DefenseResponse,
                1 => DriverEventTriggerType.TrafficInteraction,
                _ => DriverEventTriggerType.OvertakeAttempt
            };
            var eventContext = triggerType == DriverEventTriggerType.OvertakeAttempt
                ? DriverSimulationTestData.CreateEventContext(
                    triggerType,
                    relativePaceDelta: 0.24d,
                    overlapFraction: 0.62d,
                    congestionSeverity: 0.18d,
                    brakingOpportunity: false,
                    tractionOpportunity: true)
                : DriverSimulationTestData.CreateEventContext(
                    triggerType,
                    relativePaceDelta: 0.08d,
                    overlapFraction: 0.36d,
                    congestionSeverity: 0.34d,
                    sideBySide: triggerType == DriverEventTriggerType.DefenseResponse,
                    brakingOpportunity: triggerType == DriverEventTriggerType.DefenseResponse,
                    tractionOpportunity: false);
            var cadenceContext = coordinator.BuildMinisectorCadenceContext(
                new LapContext(1, FuelMassKg: 18d, TrafficDensity: 0.32d),
                index,
                isFinalMinisectorOfLap: index == trackProfile.Minisectors.Count - 1,
                isSessionBoundary: index == trackProfile.Minisectors.Count - 1);
            var request = DriverSimulationTestData.CreateRequest(
                currentEntrant,
                minisector,
                new LapContext(1, FuelMassKg: 18d, TrafficDensity: 0.32d),
                minisectorIndex: index,
                requestedTriggerType: triggerType,
                eventContext: eventContext,
                mentalCadenceContext: cadenceContext);

            var result = coordinator.CaptureMinisectorResult(_pipeline.ExecuteMinisector(request));
            results.Add(result);
            currentEntrant = result.UpdatedEntrant;
        }

        var lapCommit = coordinator.CommitLapBoundary(currentEntrant, lapNumber: 1);

        Assert.All(results, result => Assert.Equal(MentalCadenceBoundary.MinisectorSample, result.MentalCadenceContext?.Boundary));
        Assert.NotNull(results[^1].LapMentalSummary);
        Assert.Equal(3, results[^1].LapMentalSummary!.AggregateInputs.MinisectorSamples);
        Assert.Equal(3, lapCommit.LapSummary!.AggregateInputs.MinisectorSamples);
        Assert.Equal(3, lapCommit.LapSummary.AggregateInputs.EventCount);
        Assert.True(lapCommit.LapSummary.AggregateInputs.AcuteShockLoad > 0d);
        Assert.NotEqual(
            currentEntrant.DriverFoundation.Driver.DynamicState.FormState,
            lapCommit.UpdatedEntrant.DriverFoundation.Driver.DynamicState.FormState);
    }

    [Fact]
    public void ProcessTransition_SessionBoundaryUsesSummaryToMoveConfidencePressureFormAndMorale()
    {
        var foundation = DriverSimulationTestData.CreateFoundation();
        var startingState = foundation.Driver.DynamicState with
        {
            ConfidenceState = foundation.Driver.DynamicState.ConfidenceState with { ConfidenceLevel = 48d },
            PressureState = foundation.Driver.DynamicState.PressureState with { PressureLoad = 61d, PressureSpike = 0.18d },
            FormState = foundation.Driver.DynamicState.FormState with { FormLevel = 46d },
            MoraleState = foundation.Driver.DynamicState.MoraleState with { MoraleLevel = 49d, TeamSatisfaction = 47d }
        };
        var input = BuildTransitionInput(
            foundation,
            startingState,
            MentalTransitionTriggerType.SessionResult,
            new MentalCadenceContext(
                MentalCadenceBoundary.SessionBoundary,
                SessionSequence: 1,
                LapNumber: 1,
                MinisectorIndex: -1,
                IsFinalMinisectorOfLap: true,
                IsSessionBoundary: true,
                IsWeekendBoundary: false),
            sessionSummary: new SessionMentalSummary(
                "Qualifying",
                SessionDrivingMode.Qualifying,
                LapCount: 1,
                AggregateInputs: BuildAggregateInputs(
                    new MentalTransitionSignalSet(2.2d, 0.25d, 1.8d, 0.12d, 0.35d, 1.9d, 2.0d, 0.08d, 1.2d),
                    new MentalPerformanceSummary(2.1d, 0.25d, 0.08d, 1.8d, 1.9d, 1.1d, 0.05d),
                    acuteShockLoad: 0.15d,
                    routineTrendLoad: 2.4d,
                    minisectorSamples: 4,
                    eventCount: 2,
                    battleSamples: 1,
                    trafficSamples: 1,
                    issueSamples: 0)));

        var output = DriverSimulationDeterministicMentalModel.ProcessTransition(input);

        Assert.True(output.CommitTrace.AppliedBoundaryCommit);
        Assert.Equal(MentalCadenceBoundary.SessionBoundary, output.CommitTrace.CadenceContext.Boundary);
        Assert.True(output.UpdatedDynamicState.ConfidenceState.ConfidenceLevel > startingState.ConfidenceState.ConfidenceLevel);
        Assert.True(output.UpdatedDynamicState.PressureState.PressureLoad < startingState.PressureState.PressureLoad);
        Assert.True(output.UpdatedDynamicState.FormState.FormLevel > startingState.FormState.FormLevel);
        Assert.True(output.UpdatedDynamicState.MoraleState.MoraleLevel > startingState.MoraleState.MoraleLevel);
    }

    [Fact]
    public void CommitWeekendBoundary_PreparesCarryoverWithoutMutatingProfileTruth()
    {
        var entrant = CreateCadenceEntrant(recentShock: 0.38d, confidenceLevel: 51d, moraleLevel: 52d);
        var originalTruth = entrant.DriverFoundation.Driver.ProfileTruth;
        var result = DriverMentalLifecycleCoordinator.CommitWeekendBoundary(
            entrant,
            [
                new SessionMentalSummary(
                    "Qualifying",
                    SessionDrivingMode.Qualifying,
                    LapCount: 1,
                    AggregateInputs: BuildAggregateInputs(
                        new MentalTransitionSignalSet(1.4d, 0.5d, 0.6d, 0.2d, 0.6d, 1.0d, 1.1d, 0.08d, 0.6d),
                        new MentalPerformanceSummary(1.3d, 0.5d, 0.18d, 1.1d, 1.0d, 0.4d, 0.12d),
                        acuteShockLoad: 0.30d,
                        routineTrendLoad: 1.2d,
                        minisectorSamples: 3,
                        eventCount: 2,
                        battleSamples: 1,
                        trafficSamples: 1,
                        issueSamples: 0)),
                new SessionMentalSummary(
                    "Race",
                    SessionDrivingMode.Race,
                    LapCount: 1,
                    AggregateInputs: BuildAggregateInputs(
                        new MentalTransitionSignalSet(1.8d, 0.4d, 1.1d, 0.16d, 0.45d, 1.4d, 1.6d, 0.05d, 0.9d),
                        new MentalPerformanceSummary(1.8d, 0.3d, 0.12d, 1.5d, 1.6d, 0.8d, 0.08d),
                        acuteShockLoad: 0.22d,
                        routineTrendLoad: 1.8d,
                        minisectorSamples: 3,
                        eventCount: 2,
                        battleSamples: 1,
                        trafficSamples: 1,
                        issueSamples: 0))
            ]);

        Assert.Equal(originalTruth, result.UpdatedEntrant.DriverFoundation.Driver.ProfileTruth);
        Assert.Equal(2, result.WeekendSummary!.SessionCount);
        Assert.True(
            result.UpdatedEntrant.DriverFoundation.Driver.DynamicState.ConfidenceState.RecentConfidenceShock <
            entrant.DriverFoundation.Driver.DynamicState.ConfidenceState.RecentConfidenceShock);
        Assert.NotEqual(
            entrant.DriverFoundation.Driver.DynamicState.MoraleState,
            result.UpdatedEntrant.DriverFoundation.Driver.DynamicState.MoraleState);
    }

    [Fact]
    public void ProcessTransition_SeparatesAcuteShockFromSlowerTrendInfluence()
    {
        var foundation = DriverSimulationTestData.CreateFoundation();
        var startingState = foundation.Driver.DynamicState with
        {
            MoraleState = foundation.Driver.DynamicState.MoraleState with { MoraleLevel = 50d },
            FormState = foundation.Driver.DynamicState.FormState with { FormLevel = 50d }
        };
        var shockOutput = DriverSimulationDeterministicMentalModel.ProcessTransition(
            BuildTransitionInput(
                foundation,
                startingState,
                MentalTransitionTriggerType.RacecraftEventOutcome,
                new MentalCadenceContext(
                    MentalCadenceBoundary.MinisectorSample,
                    SessionSequence: 1,
                    LapNumber: 1,
                    MinisectorIndex: 1,
                    IsFinalMinisectorOfLap: false,
                    IsSessionBoundary: false,
                    IsWeekendBoundary: false),
                wetHooks: new WetMentalHooks(0.10d, 0.18d, 0d, 0.08d),
                racecraftHooks: new RacecraftMentalHooks(0d, 0.82d, 0.76d, 0d, -0.44d, 0d, 0.20d),
                performanceSummary: new MentalPerformanceSummary(0.20d, 0.72d, 0.92d, 0.05d, 0.08d, -0.64d, 0.28d),
                competitivePressure: new CompetitivePressureContext(0.28d, 0.64d, 0d, 0.20d, 0.24d, 0.18d)));
        var trendOutput = DriverSimulationDeterministicMentalModel.ProcessTransition(
            BuildTransitionInput(
                foundation,
                startingState,
                MentalTransitionTriggerType.SessionResult,
                new MentalCadenceContext(
                    MentalCadenceBoundary.SessionBoundary,
                    SessionSequence: 1,
                    LapNumber: 1,
                    MinisectorIndex: -1,
                    IsFinalMinisectorOfLap: true,
                    IsSessionBoundary: true,
                    IsWeekendBoundary: false),
                sessionSummary: new SessionMentalSummary(
                    "Race",
                    SessionDrivingMode.Race,
                    LapCount: 1,
                    AggregateInputs: BuildAggregateInputs(
                        new MentalTransitionSignalSet(2.0d, 0.3d, 1.8d, 0.12d, 0.25d, 1.7d, 2.2d, 0.06d, 1.4d),
                        new MentalPerformanceSummary(2.0d, 0.2d, 0.04d, 1.9d, 2.1d, 1.0d, 0.04d),
                        acuteShockLoad: 0.08d,
                        routineTrendLoad: 2.8d,
                        minisectorSamples: 4,
                        eventCount: 2,
                        battleSamples: 1,
                        trafficSamples: 1,
                        issueSamples: 0))));

        var shockMoraleDelta = Math.Abs(
            shockOutput.UpdatedDynamicState.MoraleState.MoraleLevel -
            startingState.MoraleState.MoraleLevel);
        var trendMoraleDelta = Math.Abs(
            trendOutput.UpdatedDynamicState.MoraleState.MoraleLevel -
            startingState.MoraleState.MoraleLevel);
        var shockFormDelta = Math.Abs(
            shockOutput.UpdatedDynamicState.FormState.FormLevel -
            startingState.FormState.FormLevel);
        var trendFormDelta = Math.Abs(
            trendOutput.UpdatedDynamicState.FormState.FormLevel -
            startingState.FormState.FormLevel);

        Assert.True(
            shockOutput.UpdatedDynamicState.PressureState.PressureSpike >
            startingState.PressureState.PressureSpike);
        Assert.True(
            shockOutput.UpdatedDynamicState.ConfidenceState.RecentConfidenceShock >
            startingState.ConfidenceState.RecentConfidenceShock);
        Assert.True(trendMoraleDelta > shockMoraleDelta);
        Assert.True(trendFormDelta > shockFormDelta);
    }

    private static SimulationEntrant CreateCadenceEntrant(
        double confidenceLevel = 54d,
        double pressureLoad = 52d,
        double recentShock = 0.08d,
        double moraleLevel = 55d)
    {
        var entrant = DriverSimulationTestData.CreateEntrant();
        return entrant.WithDriverFoundation(
            entrant.DriverFoundation with
            {
                Driver = entrant.DriverFoundation.Driver with
                {
                    DynamicState = entrant.DriverFoundation.Driver.DynamicState with
                    {
                        ConfidenceState = entrant.DriverFoundation.Driver.DynamicState.ConfidenceState with
                        {
                            ConfidenceLevel = confidenceLevel,
                            RecentConfidenceShock = recentShock
                        },
                        PressureState = entrant.DriverFoundation.Driver.DynamicState.PressureState with
                        {
                            PressureLoad = pressureLoad,
                            PressureSpike = recentShock * 0.5d
                        },
                        MoraleState = entrant.DriverFoundation.Driver.DynamicState.MoraleState with
                        {
                            MoraleLevel = moraleLevel
                        }
                    }
                }
            });
    }

    private static MentalStateTransitionInput BuildTransitionInput(
        DriverSimulationFoundation foundation,
        DriverDynamicState dynamicState,
        MentalTransitionTriggerType triggerType,
        MentalCadenceContext cadenceContext,
        WetMentalHooks? wetHooks = null,
        RacecraftMentalHooks? racecraftHooks = null,
        MentalPerformanceSummary? performanceSummary = null,
        CompetitivePressureContext? competitivePressure = null,
        LapMentalSummary? lapSummary = null,
        SessionMentalSummary? sessionSummary = null,
        WeekendMentalSummary? weekendSummary = null) =>
        new(
            triggerType,
            cadenceContext,
            foundation.Driver.ProfileTruth,
            dynamicState,
            foundation.Driver.FamiliarityState,
            foundation.Driver.RelationshipState,
            DriverSimulationPlaceholderDefaults.BuildNeutralDerivedOutputs(),
            wetHooks ?? new WetMentalHooks(0d, 0d, 0d, 0d),
            racecraftHooks ?? new RacecraftMentalHooks(0d, 0d, 0d, 0d, 0d, 0d, 0d),
            performanceSummary ?? DriverSimulationPlaceholderDefaults.BuildNeutralMentalPerformanceSummary(),
            competitivePressure ?? DriverSimulationPlaceholderDefaults.BuildNeutralCompetitivePressureContext(),
            lapSummary,
            sessionSummary,
            weekendSummary);

    private static MentalAggregateInputs BuildAggregateInputs(
        MentalTransitionSignalSet signalTotals,
        MentalPerformanceSummary performanceTotals,
        double acuteShockLoad,
        double routineTrendLoad,
        int minisectorSamples,
        int eventCount,
        int battleSamples,
        int trafficSamples,
        int issueSamples) =>
        new(
            signalTotals,
            performanceTotals,
            acuteShockLoad,
            routineTrendLoad,
            minisectorSamples,
            eventCount,
            battleSamples,
            trafficSamples,
            issueSamples);
}
