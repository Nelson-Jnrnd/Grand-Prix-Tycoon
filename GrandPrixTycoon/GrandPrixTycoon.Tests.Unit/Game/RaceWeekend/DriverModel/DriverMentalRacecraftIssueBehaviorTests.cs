using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverMentalRacecraftIssueBehaviorTests
{
    private readonly DriverSimulationPipeline _pipeline = new();

    [Fact]
    public void ExecuteMinisector_FailedBattleDropsConfidenceAndRaisesPressure()
    {
        var entrant = CreateStressedEntrant(
            confidenceLevel: 45d,
            pressureLoad: 58d,
            recentShock: 0.32d,
            activeIssue: true,
            issueSeverity: 0.54d,
            wetSurface: 0.62d);
        var request = DriverSimulationTestData.CreateRequest(
            entrant,
            lapContext: new LapContext(1, FuelMassKg: 22d, TrafficDensity: 0.46d),
            requestedTriggerType: DriverEventTriggerType.OvertakeAttempt,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.OvertakeAttempt,
                relativePaceDelta: 0.04d,
                overlapFraction: 0.26d,
                congestionSeverity: 0.42d,
                issueSeverity: 0.54d,
                visibilityCompromised: true));

        var result = _pipeline.ExecuteMinisector(request);

        Assert.False(result.RacecraftResolutionOutput.PositionConsequences.PassCompleted);
        Assert.True(result.RacecraftResolutionOutput.ActorAdvantageSignal < 0.12d);
        Assert.True(
            result.MentalStateTransitionOutput.UpdatedDynamicState.ConfidenceState.ConfidenceLevel <
            entrant.DriverFoundation.Driver.DynamicState.ConfidenceState.ConfidenceLevel);
        Assert.True(
            result.MentalStateTransitionOutput.UpdatedDynamicState.PressureState.PressureLoad >
            entrant.DriverFoundation.Driver.DynamicState.PressureState.PressureLoad);
    }

    [Fact]
    public void ExecuteMinisector_StableRecoveryConditionsRebuildConfidenceGradually()
    {
        var entrant = CreateStressedEntrant(
            confidenceLevel: 40d,
            pressureLoad: 44d,
            recentShock: 0.42d,
            activeIssue: false,
            issueSeverity: 0d,
            wetSurface: 0d);
        var request = DriverSimulationTestData.CreateRequest(
            entrant,
            lapContext: new LapContext(1, FuelMassKg: 16d, TrafficDensity: 0.20d),
            requestedTriggerType: DriverEventTriggerType.TrafficInteraction,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.TrafficInteraction,
                relativePaceDelta: 0.18d,
                overlapFraction: 0.46d,
                congestionSeverity: 0.24d,
                brakingOpportunity: false,
                tractionOpportunity: true));

        var result = _pipeline.ExecuteMinisector(request);

        Assert.True(result.RacecraftResolutionOutput.OutcomeState is RacecraftOutcomeState.AdvantageActor or RacecraftOutcomeState.CleanAbort);
        Assert.True(
            result.MentalStateTransitionOutput.UpdatedDynamicState.ConfidenceState.ConfidenceLevel >
            entrant.DriverFoundation.Driver.DynamicState.ConfidenceState.ConfidenceLevel);
        Assert.InRange(result.MentalStateTransitionOutput.RuntimeInfluenceOutputs.RecoveryMomentumFactor, 0.78d, 1.10d);
    }

    [Fact]
    public void ExecuteMinisector_WetIssueAndBattleStressRaisePressureDeterministically()
    {
        var entrant = CreateStressedEntrant(
            confidenceLevel: 52d,
            pressureLoad: 49d,
            recentShock: 0.12d,
            activeIssue: true,
            issueSeverity: 0.48d,
            wetSurface: 0.74d);
        var request = DriverSimulationTestData.CreateRequest(
            entrant,
            lapContext: new LapContext(1, FuelMassKg: 28d, TrafficDensity: 0.52d),
            requestedTriggerType: DriverEventTriggerType.DefenseResponse,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.DefenseResponse,
                relativePaceDelta: 0.22d,
                overlapFraction: 0.62d,
                congestionSeverity: 0.38d,
                issueSeverity: 0.48d,
                sideBySide: true,
                visibilityCompromised: true));

        var result = _pipeline.ExecuteMinisector(request);

        Assert.True(result.WetWeatherBehaviorOutput.WeatherGripContext.WetApplicabilityFactor > 0d);
        Assert.True(result.MentalStateTransitionOutput.UpdatedDynamicState.PressureState.PressureSpike >
                    entrant.DriverFoundation.Driver.DynamicState.PressureState.PressureSpike);
        Assert.True(result.MentalStateTransitionOutput.SignalSet.PressureIncreaseSignal >
                    result.MentalStateTransitionOutput.SignalSet.PressureReliefSignal);
    }

    [Fact]
    public void ExecuteMinisector_MentalRuntimeOutputsInfluenceDownstreamPerformanceFields()
    {
        var calmEntrant = CreateStressedEntrant(
            confidenceLevel: 68d,
            pressureLoad: 40d,
            recentShock: 0.02d,
            activeIssue: false,
            issueSeverity: 0d,
            wetSurface: 0d);
        var stressedEntrant = CreateStressedEntrant(
            confidenceLevel: 42d,
            pressureLoad: 63d,
            recentShock: 0.35d,
            activeIssue: true,
            issueSeverity: 0.44d,
            wetSurface: 0.30d);

        var calm = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(calmEntrant));
        var stressed = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(stressedEntrant));

        Assert.True(calm.MentalRuntimeInfluenceOutputs.DeliveryRealizationFactor > stressed.MentalRuntimeInfluenceOutputs.DeliveryRealizationFactor);
        Assert.True(calm.BaselinePerformanceOutput.ActivePhaseExecutionQuality > stressed.BaselinePerformanceOutput.ActivePhaseExecutionQuality);
        Assert.True(calm.BaselinePerformanceOutput.MistakeExposureFactor < stressed.BaselinePerformanceOutput.MistakeExposureFactor);
    }

    [Fact]
    public void ExecuteMinisector_OvertakeResolutionSucceedsOrFailsDeterministicallyFromContext()
    {
        var entrant = DriverSimulationTestData.CreateEntrant();
        var success = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(
            entrant,
            minisector: new MinisectorDefinition(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.4d, 0.07d, 0.04d, 0.03d),
            lapContext: new LapContext(1, FuelMassKg: 14d, TrafficDensity: 0.18d),
            requestedTriggerType: DriverEventTriggerType.OvertakeAttempt,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.OvertakeAttempt,
                relativePaceDelta: 0.30d,
                overlapFraction: 0.74d,
                congestionSeverity: 0.14d,
                brakingOpportunity: false,
                tractionOpportunity: true)));
        var failure = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(
            CreateStressedEntrant(confidenceLevel: 46d, pressureLoad: 60d, recentShock: 0.22d, activeIssue: true, issueSeverity: 0.46d, wetSurface: 0.58d),
            minisector: new MinisectorDefinition(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.4d, 0.07d, 0.04d, 0.03d),
            lapContext: new LapContext(1, FuelMassKg: 14d, TrafficDensity: 0.34d),
            requestedTriggerType: DriverEventTriggerType.OvertakeAttempt,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.OvertakeAttempt,
                relativePaceDelta: 0.06d,
                overlapFraction: 0.26d,
                congestionSeverity: 0.42d,
                issueSeverity: 0.46d,
                brakingOpportunity: false,
                tractionOpportunity: true,
                visibilityCompromised: true)));

        Assert.True(success.RacecraftResolutionOutput.PositionConsequences.PassCompleted);
        Assert.True(success.RacecraftResolutionOutput.OutcomeState == RacecraftOutcomeState.AdvantageActor);
        Assert.False(failure.RacecraftResolutionOutput.PositionConsequences.PassCompleted);
        Assert.True(failure.RacecraftResolutionOutput.ActorAdvantageSignal < success.RacecraftResolutionOutput.ActorAdvantageSignal);
        Assert.True(failure.RacecraftResolutionOutput.TimingConsequences.TimeDeltaSeconds > success.RacecraftResolutionOutput.TimingConsequences.TimeDeltaSeconds);
    }

    [Fact]
    public void ExecuteMinisector_DefenseCanHoldOrFailDeterministically()
    {
        var hold = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(
            DriverSimulationTestData.CreateEntrant(),
            minisector: new MinisectorDefinition(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.4d, 0.08d, 0.05d, 0.02d),
            lapContext: new LapContext(1, FuelMassKg: 18d, TrafficDensity: 0.24d),
            requestedTriggerType: DriverEventTriggerType.DefenseResponse,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.DefenseResponse,
                relativePaceDelta: 0.08d,
                overlapFraction: 0.42d,
                congestionSeverity: 0.18d,
                sideBySide: true)));
        var fail = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(
            CreateStressedEntrant(confidenceLevel: 47d, pressureLoad: 61d, recentShock: 0.20d, activeIssue: true, issueSeverity: 0.40d, wetSurface: 0.52d),
            minisector: new MinisectorDefinition(MinisectorPhase.Entry, MinisectorSpeedClass.Medium, 0.4d, 0.08d, 0.05d, 0.02d),
            lapContext: new LapContext(1, FuelMassKg: 18d, TrafficDensity: 0.38d),
            requestedTriggerType: DriverEventTriggerType.DefenseResponse,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.DefenseResponse,
                relativePaceDelta: 0.26d,
                overlapFraction: 0.68d,
                congestionSeverity: 0.40d,
                issueSeverity: 0.40d,
                sideBySide: true,
                visibilityCompromised: true)));

        Assert.True(hold.RacecraftResolutionOutput.PositionConsequences.PositionMaintained);
        Assert.True(hold.RacecraftResolutionOutput.OutcomeState is RacecraftOutcomeState.AdvantageActor or RacecraftOutcomeState.NeutralContinuation);
        Assert.True(fail.RacecraftResolutionOutput.PositionConsequences.PositionDelta <= 0);
        Assert.True(fail.RacecraftResolutionOutput.ActorAdvantageSignal <= hold.RacecraftResolutionOutput.ActorAdvantageSignal);
        Assert.True(fail.RacecraftResolutionOutput.StabilityConsequences.MistakeExposureSpike >=
                    hold.RacecraftResolutionOutput.StabilityConsequences.MistakeExposureSpike);
    }

    [Fact]
    public void ExecuteMinisector_TrafficInteractionProducesBoundedLocalConsequences()
    {
        var request = DriverSimulationTestData.CreateRequest(
            minisector: new MinisectorDefinition(MinisectorPhase.Apex, MinisectorSpeedClass.Medium, 0.3d, 0.07d, 0.04d, 0.01d),
            lapContext: new LapContext(1, FuelMassKg: 20d, TrafficDensity: 0.56d),
            requestedTriggerType: DriverEventTriggerType.TrafficInteraction,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.TrafficInteraction,
                relativePaceDelta: 0.14d,
                overlapFraction: 0.34d,
                congestionSeverity: 0.54d,
                brakingOpportunity: false,
                tractionOpportunity: false));

        var result = _pipeline.ExecuteMinisector(request);

        Assert.Equal(RacecraftEventType.TrafficInteraction, result.RacecraftResolutionOutput.EventType);
        Assert.InRange(result.RacecraftResolutionOutput.TimingConsequences.TimeDeltaSeconds, -0.10d, 0.25d);
        Assert.InRange(result.RacecraftResolutionOutput.StabilityConsequences.MistakeExposureSpike, 0d, 0.60d);
        Assert.Equal(0, result.RacecraftResolutionOutput.PositionConsequences.PositionDelta);
    }

    [Fact]
    public void ExecuteMinisector_WetTireAndMentalStressReduceRacecraftOutcomeQuality()
    {
        var dryResult = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(
            DriverSimulationTestData.CreateEntrant(),
            minisector: new MinisectorDefinition(MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.3d, 0.05d, 0.03d, 0.06d),
            lapContext: new LapContext(1, FuelMassKg: 12d, TrafficDensity: 0.18d),
            requestedTriggerType: DriverEventTriggerType.OvertakeAttempt,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.OvertakeAttempt,
                relativePaceDelta: 0.28d,
                overlapFraction: 0.68d,
                congestionSeverity: 0.16d,
                brakingOpportunity: false,
                tractionOpportunity: true)));
        var stressedResult = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(
            CreateStressedEntrant(confidenceLevel: 44d, pressureLoad: 64d, recentShock: 0.34d, activeIssue: true, issueSeverity: 0.44d, wetSurface: 0.78d, wornTires: true),
            minisector: new MinisectorDefinition(MinisectorPhase.Exit, MinisectorSpeedClass.High, 0.3d, 0.05d, 0.03d, 0.06d),
            lapContext: new LapContext(1, FuelMassKg: 12d, TrafficDensity: 0.34d),
            requestedTriggerType: DriverEventTriggerType.OvertakeAttempt,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.OvertakeAttempt,
                relativePaceDelta: 0.20d,
                overlapFraction: 0.52d,
                congestionSeverity: 0.34d,
                issueSeverity: 0.44d,
                brakingOpportunity: false,
                tractionOpportunity: true,
                visibilityCompromised: true)));

        Assert.True(dryResult.RacecraftResolutionOutput.ActorAdvantageSignal > stressedResult.RacecraftResolutionOutput.ActorAdvantageSignal);
        Assert.True(dryResult.RacecraftResolutionOutput.StabilityConsequences.MistakeExposureSpike <
                    stressedResult.RacecraftResolutionOutput.StabilityConsequences.MistakeExposureSpike);
    }

    [Fact]
    public void ExecuteMinisector_ActiveIssueSeverityAffectsLocalRuntimeBehavior()
    {
        var healthy = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(DriverSimulationTestData.CreateEntrant()));
        var issueEntrant = CreateStressedEntrant(
            confidenceLevel: 56d,
            pressureLoad: 48d,
            recentShock: 0.08d,
            activeIssue: true,
            issueSeverity: 0.58d,
            wetSurface: 0d);
        var issueResult = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(issueEntrant));

        Assert.True(issueResult.BaselinePerformanceOutput.LocalPaceScore < healthy.BaselinePerformanceOutput.LocalPaceScore);
        Assert.True(issueResult.BaselinePerformanceOutput.MistakeExposureFactor > healthy.BaselinePerformanceOutput.MistakeExposureFactor);
        Assert.True(issueResult.MentalStateTransitionOutput.SignalSet.PressureIncreaseSignal >
                    healthy.MentalStateTransitionOutput.SignalSet.PressureIncreaseSignal);
    }

    [Fact]
    public void ExecuteMinisector_IssueManagementEventEmitsBurdenHooksAndMentalFollowThrough()
    {
        var entrant = CreateStressedEntrant(
            confidenceLevel: 54d,
            pressureLoad: 52d,
            recentShock: 0.10d,
            activeIssue: true,
            issueSeverity: 0.64d,
            wetSurface: 0d);
        var request = DriverSimulationTestData.CreateRequest(
            entrant,
            lapContext: new LapContext(1, FuelMassKg: 24d, TrafficDensity: 0.18d),
            requestedTriggerType: DriverEventTriggerType.IssueManagement,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.IssueManagement,
                relativePaceDelta: 0.05d,
                overlapFraction: 0.24d,
                congestionSeverity: 0.14d,
                issueSeverity: 0.64d,
                brakingOpportunity: true,
                tractionOpportunity: false));

        var result = _pipeline.ExecuteMinisector(request);

        Assert.Equal(RacecraftEventType.IssueManagementIntervention, result.RacecraftResolutionOutput.EventType);
        Assert.True(result.RacecraftResolutionOutput.MentalHooks.IssueBurdenSignal > 0d);
        Assert.True(result.ImmediateConsequenceOutput.PerformanceSummary.IssueManagementBurdenSignal > 0d);
        Assert.True(result.MentalStateTransitionOutput.UpdatedDynamicState.PressureState.PressureLoad >
                    entrant.DriverFoundation.Driver.DynamicState.PressureState.PressureLoad);
    }

    [Fact]
    public void ExecuteMinisector_IssueContextInfluencesRacecraftWithoutMutatingPermanentTruth()
    {
        var healthy = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(
            DriverSimulationTestData.CreateEntrant(),
            requestedTriggerType: DriverEventTriggerType.OvertakeAttempt,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.OvertakeAttempt,
                relativePaceDelta: 0.24d,
                overlapFraction: 0.62d,
                congestionSeverity: 0.18d)));
        var issueEntrant = CreateStressedEntrant(
            confidenceLevel: 55d,
            pressureLoad: 54d,
            recentShock: 0.08d,
            activeIssue: true,
            issueSeverity: 0.60d,
            wetSurface: 0d);
        var issue = _pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest(
            issueEntrant,
            requestedTriggerType: DriverEventTriggerType.OvertakeAttempt,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.OvertakeAttempt,
                relativePaceDelta: 0.24d,
                overlapFraction: 0.62d,
                congestionSeverity: 0.18d,
                issueSeverity: 0.60d)));

        Assert.True(issue.RacecraftResolutionOutput.ActorAdvantageSignal < healthy.RacecraftResolutionOutput.ActorAdvantageSignal);
        Assert.True(issue.ImmediateConsequenceOutput.AdjustedLocalPaceScore < healthy.ImmediateConsequenceOutput.AdjustedLocalPaceScore);
        Assert.Equal(
            issueEntrant.DriverFoundation.Driver.ProfileTruth,
            issue.UpdatedEntrant.DriverFoundation.Driver.ProfileTruth);
    }

    [Fact]
    public void ExecuteMinisector_SingleShellRunsWetTireSetupReliabilityMentalAndRacecraftInCanonicalOrder()
    {
        var entrant = CreateStressedEntrant(
            confidenceLevel: 50d,
            pressureLoad: 56d,
            recentShock: 0.14d,
            activeIssue: true,
            issueSeverity: 0.52d,
            wetSurface: 0.66d,
            wornTires: true);
        var request = DriverSimulationTestData.CreateRequest(
            entrant,
            minisector: new MinisectorDefinition(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, 0.4d, 0.09d, 0.06d, 0.04d),
            lapContext: new LapContext(1, FuelMassKg: 32d, TrafficDensity: 0.42d),
            requestedTriggerType: DriverEventTriggerType.OvertakeAttempt,
            eventContext: DriverSimulationTestData.CreateEventContext(
                DriverEventTriggerType.OvertakeAttempt,
                relativePaceDelta: 0.14d,
                overlapFraction: 0.44d,
                congestionSeverity: 0.32d,
                issueSeverity: 0.52d,
                brakingOpportunity: false,
                tractionOpportunity: true,
                visibilityCompromised: true));

        var result = _pipeline.ExecuteMinisector(request);

        Assert.True(result.WetWeatherBehaviorOutput.WeatherGripContext.WetApplicabilityFactor > 0d);
        Assert.True(result.TireModelOutput.UpdatedState.DistanceKmOnSet > entrant.DriverFoundation.TireState.DistanceKmOnSet);
        Assert.True(result.RacecraftEvaluation.TriggerType != DriverEventTriggerType.None);
        Assert.NotEqual(entrant.DriverFoundation.Driver.DynamicState, result.UpdatedEntrant.DriverFoundation.Driver.DynamicState);
        Assert.Equal(
            [
                DriverSimulationPipelineStage.LoadLocalTruthContext,
                DriverSimulationPipelineStage.DeriveSharedOutputs,
                DriverSimulationPipelineStage.FoldMentalRuntimeInfluence,
                DriverSimulationPipelineStage.ResolveWetLayer,
                DriverSimulationPipelineStage.AssembleFinalTireInput,
                DriverSimulationPipelineStage.UpdateTireTruth,
                DriverSimulationPipelineStage.ResolveBaselineLocalPaceMistakeExposure,
                DriverSimulationPipelineStage.EvaluateRacecraftTriggers,
                DriverSimulationPipelineStage.ResolveRacecraft,
                DriverSimulationPipelineStage.ApplyImmediateLocalConsequences,
                DriverSimulationPipelineStage.EmitProcessMentalTriggers,
                DriverSimulationPipelineStage.FinalizeMinisector
            ],
            result.ExecutionTrace.Select(x => x.Stage).ToList());
    }

    private static SimulationEntrant CreateStressedEntrant(
        double confidenceLevel,
        double pressureLoad,
        double recentShock,
        bool activeIssue,
        double issueSeverity,
        double wetSurface,
        bool wornTires = false)
    {
        var entrant = DriverSimulationTestData.CreateEntrant();
        var wetState = entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState with
        {
            SurfaceWetnessFraction = wetSurface,
            StandingWaterFraction = wetSurface > 0d ? Math.Clamp(wetSurface * 0.24d, 0d, 0.22d) : 0d,
            VisibilityFraction = wetSurface > 0d ? 0.82d : 1.0d,
            SurfaceStateClass = wetSurface > 0d ? SurfaceStateClass.Wet : SurfaceStateClass.Dry
        };
        var issueState = entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState with
        {
            HasActiveIssue = activeIssue,
            IssueSeverity = activeIssue ? issueSeverity : 0d,
            ReliabilityBuffer = activeIssue ? 0.88d : entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.ReliabilityBuffer,
            DeratingResistance = activeIssue ? 0.86d : entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.DeratingResistance,
            FailureResistance = activeIssue ? 0.84d : entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState.FailureResistance
        };
        var tireState = wornTires
            ? entrant.DriverFoundation.TireState with
            {
                FrontAxle = entrant.DriverFoundation.TireState.FrontAxle with
                {
                    WearFraction = 0.34d,
                    SurfaceTemperatureC = 118d,
                    CarcassTemperatureC = 102d,
                    ConditionLossFraction = 0.22d
                },
                RearAxle = entrant.DriverFoundation.TireState.RearAxle with
                {
                    WearFraction = 0.31d,
                    SurfaceTemperatureC = 116d,
                    CarcassTemperatureC = 100d,
                    ConditionLossFraction = 0.20d
                }
            }
            : entrant.DriverFoundation.TireState;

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
                            PressureSpike = recentShock * 0.6d
                        }
                    }
                },
                TireState = tireState,
                ExternalContextRefs = entrant.DriverFoundation.ExternalContextRefs with
                {
                    WeatherTrackState = wetState,
                    VehiclePerformanceState = issueState
                }
            });
    }
}
