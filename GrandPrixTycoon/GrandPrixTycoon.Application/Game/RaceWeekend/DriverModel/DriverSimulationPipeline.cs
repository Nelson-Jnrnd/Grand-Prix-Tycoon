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
            new PlaceholderSharedDriverDerivationStage(),
            new PlaceholderMentalRuntimeInfluenceStage(),
            new DeterministicWetWeatherResolutionStage(),
            new PlaceholderTireInputAssemblyStage(),
            new PlaceholderTireModelStage(),
            new PlaceholderBaselineDriverPerformanceStage(),
            new PlaceholderRacecraftTriggerStage(),
            new PlaceholderRacecraftResolutionStage(),
            new PlaceholderImmediateDriverConsequenceStage(),
            new PlaceholderMentalTransitionStage())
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
        var racecraftEvaluation = _racecraftTriggerStage.Evaluate(request, derivationInput, baselinePerformanceOutput);

        AppendStage(trace, DriverSimulationPipelineStage.ResolveRacecraft);
        var racecraftResolutionOutput = _racecraftResolutionStage.Resolve(request, racecraftEvaluation);

        AppendStage(trace, DriverSimulationPipelineStage.ApplyImmediateLocalConsequences);
        var immediateConsequenceOutput = _immediateDriverConsequenceStage.Apply(
            request,
            finalDerivedOutputs,
            baselinePerformanceOutput,
            racecraftResolutionOutput);

        AppendStage(trace, DriverSimulationPipelineStage.EmitProcessMentalTriggers);
        var mentalTransitionOutput = _mentalTransitionStage.Process(
            request,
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
            ExecutionTrace: trace);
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
            sharedDerivedOutputs.TireInteraction,
            sharedDerivedOutputs.BalanceInteraction,
            sharedDerivedOutputs.RacecraftBase);
    }

    private static SimulationEntrant FinalizeEntrantState(
        SimulationEntrant entrant,
        TireSetState updatedTireState,
        DriverBeliefState updatedBeliefState,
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
