using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

public sealed class DriverSimulationPipeline : IDriverSimulationPipeline
{
    private readonly ISharedDriverDerivationStage _sharedDriverDerivationStage;
    private readonly IMentalRuntimeInfluenceStage _mentalRuntimeInfluenceStage;
    private readonly IWetWeatherResolutionStage _wetWeatherResolutionStage;
    private readonly ITireInputAssemblyStage _tireInputAssemblyStage;
    private readonly ITireModelStage _tireModelStage;
    private readonly IBaselineDriverPerformanceStage _baselineDriverPerformanceStage;
    private readonly IRacecraftTriggerStage _racecraftTriggerStage;
    private readonly IRacecraftResolutionStage _racecraftResolutionStage;
    private readonly IImmediateDriverConsequenceStage _immediateDriverConsequenceStage;
    private readonly IMentalTransitionStage _mentalTransitionStage;

    public DriverSimulationPipeline()
        : this(
            new DeterministicSharedDriverDerivationStage(),
            new DeterministicMentalRuntimeInfluenceStage(),
            new DeterministicWetWeatherResolutionStage(),
            new DeterministicTireInputAssemblyStage(),
            new DeterministicTireModelStage(),
            new DeterministicBaselineDriverPerformanceStage(),
            new DeterministicRacecraftTriggerStage(),
            new DeterministicRacecraftResolutionStage(),
            new DeterministicImmediateDriverConsequenceStage(),
            new DeterministicMentalTransitionStage())
    {
    }

    public DriverSimulationPipeline(
        ISharedDriverDerivationStage sharedDriverDerivationStage,
        IMentalRuntimeInfluenceStage mentalRuntimeInfluenceStage,
        IWetWeatherResolutionStage wetWeatherResolutionStage,
        ITireInputAssemblyStage tireInputAssemblyStage,
        ITireModelStage tireModelStage,
        IBaselineDriverPerformanceStage baselineDriverPerformanceStage,
        IRacecraftTriggerStage racecraftTriggerStage,
        IRacecraftResolutionStage racecraftResolutionStage,
        IImmediateDriverConsequenceStage immediateDriverConsequenceStage,
        IMentalTransitionStage mentalTransitionStage)
    {
        _sharedDriverDerivationStage = sharedDriverDerivationStage ?? throw new ArgumentNullException(nameof(sharedDriverDerivationStage));
        _mentalRuntimeInfluenceStage = mentalRuntimeInfluenceStage ?? throw new ArgumentNullException(nameof(mentalRuntimeInfluenceStage));
        _wetWeatherResolutionStage = wetWeatherResolutionStage ?? throw new ArgumentNullException(nameof(wetWeatherResolutionStage));
        _tireInputAssemblyStage = tireInputAssemblyStage ?? throw new ArgumentNullException(nameof(tireInputAssemblyStage));
        _tireModelStage = tireModelStage ?? throw new ArgumentNullException(nameof(tireModelStage));
        _baselineDriverPerformanceStage = baselineDriverPerformanceStage ?? throw new ArgumentNullException(nameof(baselineDriverPerformanceStage));
        _racecraftTriggerStage = racecraftTriggerStage ?? throw new ArgumentNullException(nameof(racecraftTriggerStage));
        _racecraftResolutionStage = racecraftResolutionStage ?? throw new ArgumentNullException(nameof(racecraftResolutionStage));
        _immediateDriverConsequenceStage = immediateDriverConsequenceStage ?? throw new ArgumentNullException(nameof(immediateDriverConsequenceStage));
        _mentalTransitionStage = mentalTransitionStage ?? throw new ArgumentNullException(nameof(mentalTransitionStage));
    }

    public DriverMinisectorExecutionResult ExecuteMinisector(DriverMinisectorExecutionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var trace = new List<DriverSimulationStageTraceEntry>();
        var cadenceContext = request.MentalCadenceContext ?? new MentalCadenceContext(
            MentalCadenceBoundary.MinisectorSample,
            SessionSequence: 0,
            LapNumber: request.LapContext.LapNumber,
            MinisectorIndex: request.MinisectorIndex,
            IsFinalMinisectorOfLap: false,
            IsSessionBoundary: false,
            IsWeekendBoundary: false);
        AppendStage(trace, DriverSimulationPipelineStage.LoadLocalTruthContext);

        var derivationInput = BuildDerivationInput(request);

        AppendStage(trace, DriverSimulationPipelineStage.DeriveSharedOutputs);
        var sharedDerivedOutputs = _sharedDriverDerivationStage.Derive(derivationInput);

        AppendStage(trace, DriverSimulationPipelineStage.FoldMentalRuntimeInfluence);
        var mentalRuntimeInfluenceOutputs = _mentalRuntimeInfluenceStage.Resolve(derivationInput, sharedDerivedOutputs);
        var runtimeAdjustedOutputs = ApplyMentalRuntimeInfluence(sharedDerivedOutputs, mentalRuntimeInfluenceOutputs);

        AppendStage(trace, DriverSimulationPipelineStage.ResolveWetLayer);
        var wetWeatherBehaviorOutput = _wetWeatherResolutionStage.Resolve(derivationInput, runtimeAdjustedOutputs);
        var finalDerivedOutputs = wetWeatherBehaviorOutput.AdjustedDriverOutputs.ToDriverDerivedOutputs();

        AppendStage(trace, DriverSimulationPipelineStage.AssembleFinalTireInput);
        var tireModelInput = _tireInputAssemblyStage.Assemble(
            request,
            derivationInput,
            finalDerivedOutputs,
            wetWeatherBehaviorOutput);

        AppendStage(trace, DriverSimulationPipelineStage.UpdateTireTruth);
        var tireModelOutput = _tireModelStage.Update(tireModelInput);

        AppendStage(trace, DriverSimulationPipelineStage.ResolveBaselineLocalPaceMistakeExposure);
        var baselinePerformanceOutput = _baselineDriverPerformanceStage.Resolve(
            request,
            derivationInput,
            finalDerivedOutputs,
            mentalRuntimeInfluenceOutputs,
            wetWeatherBehaviorOutput,
            tireModelOutput);

        AppendStage(trace, DriverSimulationPipelineStage.EvaluateRacecraftTriggers);
        var racecraftEvaluation = _racecraftTriggerStage.Evaluate(
            request,
            derivationInput,
            baselinePerformanceOutput,
            mentalRuntimeInfluenceOutputs,
            wetWeatherBehaviorOutput,
            tireModelOutput);

        AppendStage(trace, DriverSimulationPipelineStage.ResolveRacecraft);
        var racecraftResolutionOutput = _racecraftResolutionStage.Resolve(
            request,
            derivationInput,
            baselinePerformanceOutput,
            mentalRuntimeInfluenceOutputs,
            wetWeatherBehaviorOutput,
            tireModelOutput,
            racecraftEvaluation);

        AppendStage(trace, DriverSimulationPipelineStage.ApplyImmediateLocalConsequences);
        var immediateConsequenceOutput = _immediateDriverConsequenceStage.Apply(
            request,
            derivationInput,
            finalDerivedOutputs,
            baselinePerformanceOutput,
            mentalRuntimeInfluenceOutputs,
            wetWeatherBehaviorOutput,
            racecraftResolutionOutput);

        AppendStage(trace, DriverSimulationPipelineStage.EmitProcessMentalTriggers);
        var mentalTransitionOutput = _mentalTransitionStage.Process(
            request,
            derivationInput,
            finalDerivedOutputs,
            mentalRuntimeInfluenceOutputs,
            wetWeatherBehaviorOutput,
            baselinePerformanceOutput,
            immediateConsequenceOutput,
            racecraftResolutionOutput);

        AppendStage(trace, DriverSimulationPipelineStage.FinalizeMinisector);
        var updatedEntrant = FinalizeEntrantState(
            request.Entrant,
            tireModelOutput.UpdatedState,
            immediateConsequenceOutput.UpdatedBeliefState,
            mentalTransitionOutput);

        return new DriverMinisectorExecutionResult(
            UpdatedEntrant: updatedEntrant,
            Minisector: request.Minisector,
            SharedDerivedOutputs: sharedDerivedOutputs,
            FinalDerivedOutputs: finalDerivedOutputs,
            MentalRuntimeInfluenceOutputs: mentalRuntimeInfluenceOutputs,
            WetWeatherBehaviorOutput: wetWeatherBehaviorOutput,
            TireModelInput: tireModelInput,
            TireModelOutput: tireModelOutput,
            BaselinePerformanceOutput: baselinePerformanceOutput,
            RacecraftEvaluation: racecraftEvaluation,
            RacecraftResolutionOutput: racecraftResolutionOutput,
            ImmediateConsequenceOutput: immediateConsequenceOutput,
            MentalStateTransitionOutput: mentalTransitionOutput,
            ExecutionTrace: trace,
            MentalCadenceContext: cadenceContext,
            LapMentalSummary: null,
            SessionMentalSummary: null,
            WeekendMentalSummary: null,
            RacecraftContinuityContext: request.EventContext?.ContinuityContext);
    }

    private static DriverDerivationInput BuildDerivationInput(DriverMinisectorExecutionRequest request)
    {
        var driverFoundation = request.Entrant.DriverFoundation;
        var minisectorContext = new MinisectorContext(
            request.Minisector.Phase,
            request.Minisector.SpeedClass,
            request.MinisectorLengthMeters,
            request.NominalDeltaTimeSeconds,
            request.MinisectorIndex,
            request.RequestedTriggerType);

        return new DriverDerivationInput(
            driverFoundation.Driver.ProfileTruth,
            driverFoundation.Driver.DynamicState,
            driverFoundation.Driver.FamiliarityState,
            driverFoundation.Driver.RelationshipState,
            driverFoundation.ExternalContextRefs.VehiclePerformanceState,
            driverFoundation.ExternalContextRefs.SetupBalanceState,
            driverFoundation.TireState,
            driverFoundation.ExternalContextRefs.TireCompoundDefinition,
            driverFoundation.ExternalContextRefs.WeatherTrackState,
            driverFoundation.ExternalContextRefs.SessionContext,
            request.LapContext,
            minisectorContext,
            driverFoundation.ExternalContextRefs.DrivingIntentContext);
    }

    private static DriverDerivedOutputs ApplyMentalRuntimeInfluence(
        DriverDerivedOutputs sharedDerivedOutputs,
        MentalRuntimeInfluenceOutputs mentalRuntimeInfluenceOutputs)
    {
        return new DriverDerivedOutputs(
            new PhaseExecutionOutputs(
                sharedDerivedOutputs.PhaseExecution.EntryExecutionQuality *
                mentalRuntimeInfluenceOutputs.DeliveryRealizationFactor *
                mentalRuntimeInfluenceOutputs.PressureExecutionModifier,
                sharedDerivedOutputs.PhaseExecution.ApexExecutionQuality *
                mentalRuntimeInfluenceOutputs.DeliveryRealizationFactor *
                mentalRuntimeInfluenceOutputs.PressureExecutionModifier,
                sharedDerivedOutputs.PhaseExecution.ExitExecutionQuality *
                mentalRuntimeInfluenceOutputs.DeliveryRealizationFactor *
                mentalRuntimeInfluenceOutputs.PressureExecutionModifier,
                sharedDerivedOutputs.PhaseExecution.StraightExecutionQuality *
                mentalRuntimeInfluenceOutputs.DeliveryRealizationFactor *
                mentalRuntimeInfluenceOutputs.PressureExecutionModifier),
            new MistakeExposureOutputs(
                sharedDerivedOutputs.MistakeExposure.SmallMistakeTendencyEntry *
                mentalRuntimeInfluenceOutputs.MistakeEscalationModifier,
                sharedDerivedOutputs.MistakeExposure.SmallMistakeTendencyApex *
                mentalRuntimeInfluenceOutputs.MistakeEscalationModifier,
                sharedDerivedOutputs.MistakeExposure.SmallMistakeTendencyExit *
                mentalRuntimeInfluenceOutputs.MistakeEscalationModifier,
                sharedDerivedOutputs.MistakeExposure.SmallMistakeTendencyStraight *
                mentalRuntimeInfluenceOutputs.MistakeEscalationModifier,
                sharedDerivedOutputs.MistakeExposure.LargeMistakeEscalationEntry *
                mentalRuntimeInfluenceOutputs.MistakeEscalationModifier,
                sharedDerivedOutputs.MistakeExposure.LargeMistakeEscalationApex *
                mentalRuntimeInfluenceOutputs.MistakeEscalationModifier,
                sharedDerivedOutputs.MistakeExposure.LargeMistakeEscalationExit *
                mentalRuntimeInfluenceOutputs.MistakeEscalationModifier,
                sharedDerivedOutputs.MistakeExposure.LargeMistakeEscalationStraight *
                mentalRuntimeInfluenceOutputs.MistakeEscalationModifier),
            new TireInteractionOutputs(
                sharedDerivedOutputs.TireInteraction.EntrySlipDemand,
                sharedDerivedOutputs.TireInteraction.ApexScrubDemand,
                sharedDerivedOutputs.TireInteraction.ExitTractionSlipDemand,
                Math.Clamp(
                    sharedDerivedOutputs.TireInteraction.ConditionAdaptationQuality *
                    mentalRuntimeInfluenceOutputs.AdaptationTrustFactor *
                    mentalRuntimeInfluenceOutputs.RecoveryMomentumFactor,
                    0.10d,
                    0.99d)),
            sharedDerivedOutputs.BalanceInteraction,
            new RacecraftBaseOutputs(
                StartReactionQuality: Math.Clamp(
                    sharedDerivedOutputs.RacecraftBase.StartReactionQuality *
                    mentalRuntimeInfluenceOutputs.PressureExecutionModifier *
                    mentalRuntimeInfluenceOutputs.RiskCompressionFactor,
                    20d,
                    99d),
                RestartReactionQuality: Math.Clamp(
                    sharedDerivedOutputs.RacecraftBase.RestartReactionQuality *
                    mentalRuntimeInfluenceOutputs.PressureExecutionModifier *
                    mentalRuntimeInfluenceOutputs.RiskCompressionFactor,
                    20d,
                    99d),
                TrafficAdaptationQuality: Math.Clamp(
                    sharedDerivedOutputs.RacecraftBase.TrafficAdaptationQuality *
                    mentalRuntimeInfluenceOutputs.AdaptationTrustFactor,
                    20d,
                    99d),
                AttackDecisionQuality: Math.Clamp(
                    sharedDerivedOutputs.RacecraftBase.AttackDecisionQuality *
                    mentalRuntimeInfluenceOutputs.RiskCompressionFactor *
                    mentalRuntimeInfluenceOutputs.DeliveryRealizationFactor,
                    20d,
                    99d),
                DefenseStabilityQuality: Math.Clamp(
                    sharedDerivedOutputs.RacecraftBase.DefenseStabilityQuality *
                    mentalRuntimeInfluenceOutputs.PressureExecutionModifier *
                    mentalRuntimeInfluenceOutputs.RecoveryMomentumFactor,
                    20d,
                    99d),
                IssueManagementQuality: Math.Clamp(
                    sharedDerivedOutputs.RacecraftBase.IssueManagementQuality *
                    mentalRuntimeInfluenceOutputs.AdaptationTrustFactor *
                    mentalRuntimeInfluenceOutputs.RecoveryMomentumFactor,
                    20d,
                    99d)));
    }

    private static SimulationEntrant FinalizeEntrantState(
        SimulationEntrant entrant,
        TireSetState updatedTireState,
        DriverBeliefEstimateState updatedBeliefState,
        MentalStateTransitionOutput mentalStateTransitionOutput)
    {
        var currentDriver = entrant.DriverFoundation.Driver;
        var updatedDriver = currentDriver with
        {
            DynamicState = mentalStateTransitionOutput.UpdatedDynamicState,
            RelationshipState = mentalStateTransitionOutput.UpdatedRelationshipState
        };

        return entrant.WithDriverFoundation(
            entrant.DriverFoundation
                .WithDriver(updatedDriver)
                .WithBeliefState(updatedBeliefState)
                .WithTireState(updatedTireState));
    }

    private static void AppendStage(
        ICollection<DriverSimulationStageTraceEntry> trace,
        DriverSimulationPipelineStage stage) =>
        trace.Add(new DriverSimulationStageTraceEntry(stage, trace.Count + 1));
}
