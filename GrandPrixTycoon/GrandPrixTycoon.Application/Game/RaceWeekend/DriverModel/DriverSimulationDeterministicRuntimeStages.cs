using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

public sealed class DeterministicMentalRuntimeInfluenceStage : IMentalRuntimeInfluenceStage
{
    private readonly MentalModelTuning _tuning;

    public DeterministicMentalRuntimeInfluenceStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicMentalRuntimeInfluenceStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.MentalModel;
    }

    public MentalRuntimeInfluenceOutputs Resolve(DriverDerivationInput input, DriverDerivedOutputs sharedDerivedOutputs)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(sharedDerivedOutputs);

        return DriverSimulationDeterministicMentalModel.BuildRuntimeInfluenceOutputs(input, sharedDerivedOutputs, _tuning);
    }
}

public sealed class DeterministicRacecraftTriggerStage : IRacecraftTriggerStage
{
    private readonly RacecraftTuning _tuning;

    public DeterministicRacecraftTriggerStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicRacecraftTriggerStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.Racecraft;
    }

    public DriverRacecraftEvaluation Evaluate(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        TireModelOutput tireModelOutput)
    {
        return DriverSimulationDeterministicRacecraftModel.EvaluateTrigger(
            request,
            input,
            baselinePerformanceOutput,
            mentalRuntimeInfluenceOutputs,
            wetWeatherBehaviorOutput,
            tireModelOutput,
            _tuning);
    }
}

public sealed class DeterministicRacecraftResolutionStage : IRacecraftResolutionStage
{
    private readonly RacecraftTuning _tuning;

    public DeterministicRacecraftResolutionStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicRacecraftResolutionStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.Racecraft;
    }

    public RacecraftEventResolutionOutput Resolve(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        TireModelOutput tireModelOutput,
        DriverRacecraftEvaluation racecraftEvaluation)
    {
        return DriverSimulationDeterministicRacecraftModel.ResolveEvent(
            request,
            input,
            baselinePerformanceOutput,
            mentalRuntimeInfluenceOutputs,
            wetWeatherBehaviorOutput,
            tireModelOutput,
            racecraftEvaluation,
            _tuning);
    }
}

public sealed class DeterministicImmediateDriverConsequenceStage : IImmediateDriverConsequenceStage
{
    private readonly DryModelTuning _tuning;

    public DeterministicImmediateDriverConsequenceStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicImmediateDriverConsequenceStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.DryModel;
    }

    public DriverImmediateConsequenceOutput Apply(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        RacecraftEventResolutionOutput racecraftResolutionOutput)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(finalDerivedOutputs);
        ArgumentNullException.ThrowIfNull(baselinePerformanceOutput);
        ArgumentNullException.ThrowIfNull(mentalRuntimeInfluenceOutputs);
        ArgumentNullException.ThrowIfNull(wetWeatherBehaviorOutput);
        ArgumentNullException.ThrowIfNull(racecraftResolutionOutput);

        var timeNormalization = Math.Max(request.NominalDeltaTimeSeconds, 1d);
        var timeImpact = Math.Clamp(racecraftResolutionOutput.TimingConsequences.TimeDeltaSeconds / timeNormalization, -0.30d, 0.30d);
        var momentumFactor = 1d + racecraftResolutionOutput.TimingConsequences.MomentumDeltaFactor;
        var offLinePenalty = racecraftResolutionOutput.StabilityConsequences.OffLinePenaltyFactor;
        var issueBurden = racecraftResolutionOutput.MentalHooks.IssueBurdenSignal;

        var adjustedActivePhaseExecutionQuality = Math.Clamp(
            baselinePerformanceOutput.ActivePhaseExecutionQuality *
            (1d - (timeImpact * 0.32d)) *
            Math.Clamp(momentumFactor, 0.86d, 1.12d) /
            Math.Clamp(offLinePenalty, 1d, 1.35d),
            20d,
            99d);

        var adjustedLocalPaceScore = Math.Clamp(
            baselinePerformanceOutput.LocalPaceScore *
            (1d - (timeImpact * 0.45d)) *
            Math.Clamp(momentumFactor, 0.84d, 1.12d) *
            Math.Clamp(1d - (issueBurden * 0.06d), 0.82d, 1d),
            20d,
            120d);

        var adjustedMistakeExposureFactor = Math.Clamp(
            baselinePerformanceOutput.MistakeExposureFactor +
            racecraftResolutionOutput.StabilityConsequences.MistakeExposureSpike +
            ((offLinePenalty - 1d) * 0.18d) +
            (issueBurden * 0.06d),
            0d,
            1d);

        var activePhase = request.Minisector.Phase;
        var currentBelief = request.Entrant.DriverFoundation.BeliefEstimateState;
        var blendedEstimate = BlendActivePhaseEstimate(
            currentBelief,
            activePhase,
            adjustedActivePhaseExecutionQuality,
            _tuning);
        var updatedBeliefState = blendedEstimate with
        {
            EstimatedConfidenceRead = Math.Clamp(
                currentBelief.EstimatedConfidenceRead +
                ((racecraftResolutionOutput.MentalHooks.ConfidencePositiveSignal - racecraftResolutionOutput.MentalHooks.ConfidenceNegativeSignal) * 8d) +
                ((mentalRuntimeInfluenceOutputs.RecoveryMomentumFactor - 1d) * 18d),
                1d,
                99d),
            EstimateConfidence = Math.Clamp(
                currentBelief.EstimateConfidence +
                (Math.Abs(timeImpact) * 0.05d) +
                (adjustedMistakeExposureFactor * 0.04d),
                0.30d,
                0.98d)
        };

        var baselineExpectation = Math.Max(baselinePerformanceOutput.LocalPaceScore, 1d);
        var resultVsExpectation = Math.Clamp(
            (adjustedLocalPaceScore - baselineExpectation) / baselineExpectation,
            -1d,
            1d);
        var performanceSummary = new MentalPerformanceSummary(
            ExecutionCleanlinessSignal: Math.Clamp(
                0.62d +
                ((adjustedActivePhaseExecutionQuality - baselinePerformanceOutput.ActivePhaseExecutionQuality) / 80d) -
                (adjustedMistakeExposureFactor * 0.36d) -
                (Math.Max(0d, timeImpact) * 0.18d),
                0d,
                1d),
            ExecutionErrorLoad: Math.Clamp(
                adjustedMistakeExposureFactor +
                Math.Max(0d, timeImpact) * 0.40d +
                (racecraftResolutionOutput.OutcomeState == RacecraftOutcomeState.AdvantageOpponent ? 0.08d : 0d),
                0d,
                1d),
            MajorMistakeShockSignal: Math.Clamp(
                (racecraftResolutionOutput.EventCausedMistakeExposureSpike ? 0.20d : 0d) +
                (racecraftResolutionOutput.StabilityConsequences.MistakeExposureSpike * 0.80d),
                0d,
                1d),
            AdaptationSuccessSignal: Math.Clamp(
                (mentalRuntimeInfluenceOutputs.AdaptationTrustFactor - 0.82d) +
                (racecraftResolutionOutput.EventFailedCleanly ? 0.10d : 0d) +
                (racecraftResolutionOutput.EventType == RacecraftEventType.IssueManagementIntervention &&
                 racecraftResolutionOutput.OutcomeState != RacecraftOutcomeState.EscalatedInstability
                    ? 0.12d
                    : 0d) +
                (wetWeatherBehaviorOutput.MentalHooks.AdaptationReliefSignal * 0.20d),
                0d,
                1d),
            RhythmStabilitySignal: Math.Clamp(
                0.58d +
                (mentalRuntimeInfluenceOutputs.RecoveryMomentumFactor - 0.85d) -
                (adjustedMistakeExposureFactor * 0.28d) -
                (Math.Abs(timeImpact) * 0.16d),
                0d,
                1d),
            ResultVsExpectationSignal: resultVsExpectation,
            IssueManagementBurdenSignal: Math.Clamp(
                issueBurden +
                (input.VehiclePerformanceState.HasActiveIssue ? input.VehiclePerformanceState.IssueSeverity * 0.22d : 0d),
                0d,
                1d));

        return new DriverImmediateConsequenceOutput(
            UpdatedBeliefState: updatedBeliefState,
            AdjustedActivePhaseExecutionQuality: adjustedActivePhaseExecutionQuality,
            AdjustedLocalPaceScore: adjustedLocalPaceScore,
            AdjustedMistakeExposureFactor: adjustedMistakeExposureFactor,
            PerformanceSummary: performanceSummary);
    }

    private static DriverBeliefEstimateState BlendActivePhaseEstimate(
        DriverBeliefEstimateState currentBelief,
        MinisectorPhase phase,
        double observedExecution,
        DryModelTuning tuning)
    {
        var blend = tuning.ActiveBeliefBlend;
        return phase switch
        {
            MinisectorPhase.Entry => currentBelief with
            {
                EstimatedEntryExecution = Math.Clamp(
                    (currentBelief.EstimatedEntryExecution * (1d - blend)) + (observedExecution * blend),
                    1d,
                    99d)
            },
            MinisectorPhase.Apex => currentBelief with
            {
                EstimatedApexExecution = Math.Clamp(
                    (currentBelief.EstimatedApexExecution * (1d - blend)) + (observedExecution * blend),
                    1d,
                    99d)
            },
            MinisectorPhase.Exit => currentBelief with
            {
                EstimatedExitExecution = Math.Clamp(
                    (currentBelief.EstimatedExitExecution * (1d - blend)) + (observedExecution * blend),
                    1d,
                    99d)
            },
            _ => currentBelief with
            {
                EstimatedStraightExecution = Math.Clamp(
                    (currentBelief.EstimatedStraightExecution * (1d - blend)) + (observedExecution * blend),
                    1d,
                    99d)
            }
        };
    }
}

public sealed class DeterministicMentalTransitionStage : IMentalTransitionStage
{
    private readonly MentalModelTuning _tuning;

    public DeterministicMentalTransitionStage()
        : this(Step8DriverModelTuningDefaults.Current)
    {
    }

    internal DeterministicMentalTransitionStage(Step8DriverModelTuning tuning)
    {
        ArgumentNullException.ThrowIfNull(tuning);
        _tuning = tuning.MentalModel;
    }

    public MentalStateTransitionOutput Process(
        DriverMinisectorExecutionRequest request,
        DriverDerivationInput input,
        DriverDerivedOutputs finalDerivedOutputs,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs,
        WetWeatherBehaviorOutput wetWeatherBehaviorOutput,
        DriverBaselinePerformanceOutput baselinePerformanceOutput,
        DriverImmediateConsequenceOutput immediateConsequenceOutput,
        RacecraftEventResolutionOutput racecraftResolutionOutput)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(finalDerivedOutputs);
        ArgumentNullException.ThrowIfNull(mentalRuntimeInfluenceOutputs);
        ArgumentNullException.ThrowIfNull(wetWeatherBehaviorOutput);
        ArgumentNullException.ThrowIfNull(baselinePerformanceOutput);
        ArgumentNullException.ThrowIfNull(immediateConsequenceOutput);
        ArgumentNullException.ThrowIfNull(racecraftResolutionOutput);

        var transitionInput = DriverSimulationDeterministicMentalModel.BuildTransitionInput(
            request,
            input,
            finalDerivedOutputs,
            wetWeatherBehaviorOutput,
            baselinePerformanceOutput,
            immediateConsequenceOutput,
            racecraftResolutionOutput,
            _tuning);

        return DriverSimulationDeterministicMentalModel.ProcessTransition(transitionInput, _tuning);
    }
}
