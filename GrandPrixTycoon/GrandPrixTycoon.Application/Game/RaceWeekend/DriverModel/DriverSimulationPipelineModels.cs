using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

public enum DriverSimulationPipelineStage
{
    LoadLocalTruthContext = 1,
    DeriveSharedOutputs = 2,
    FoldMentalRuntimeInfluence = 3,
    ResolveWetLayer = 4,
    AssembleFinalTireInput = 5,
    UpdateTireTruth = 6,
    ResolveBaselineLocalPaceMistakeExposure = 7,
    EvaluateRacecraftTriggers = 8,
    ResolveRacecraft = 9,
    ApplyImmediateLocalConsequences = 10,
    EmitProcessMentalTriggers = 11,
    FinalizeMinisector = 12
}

public sealed record DriverSimulationStageTraceEntry(
    DriverSimulationPipelineStage Stage,
    int Sequence);

public sealed record DriverMinisectorExecutionRequest(
    SimulationEntrant Entrant,
    SeriesSimulationProfile SeriesProfile,
    MinisectorDefinition Minisector,
    LapContext LapContext,
    int MinisectorIndex,
    int BaseSeed,
    double MinisectorLengthMeters,
    double NominalDeltaTimeSeconds,
    DriverEventTriggerType RequestedTriggerType = DriverEventTriggerType.None,
    RacecraftEventContext? EventContext = null,
    MentalCadenceContext? MentalCadenceContext = null);

public sealed record DriverBaselinePerformanceOutput(
    DriverDerivedOutputs FinalDerivedOutputs,
    double ActivePhaseExecutionQuality,
    double LocalPaceScore,
    double MistakeExposureFactor,
    double SetupExtraction,
    double ConsistencyRetention,
    double TireRetentionFactor,
    double ReliabilityBuffer);

public sealed record DriverRacecraftEvaluation(
    DriverEventTriggerType TriggerType,
    RacecraftEventContext? EventContext);

public sealed record DriverImmediateConsequenceOutput(
    DriverBeliefEstimateState UpdatedBeliefState,
    double AdjustedActivePhaseExecutionQuality,
    double AdjustedLocalPaceScore,
    double AdjustedMistakeExposureFactor,
    MentalPerformanceSummary PerformanceSummary);

public sealed record DriverMinisectorExecutionResult(
    SimulationEntrant UpdatedEntrant,
    MinisectorDefinition Minisector,
    DriverDerivedOutputs SharedDerivedOutputs,
    DriverDerivedOutputs FinalDerivedOutputs,
    MentalRuntimeInfluenceOutputs MentalRuntimeInfluenceOutputs,
    WetWeatherBehaviorOutput WetWeatherBehaviorOutput,
    TireModelInput TireModelInput,
    TireModelOutput TireModelOutput,
    DriverBaselinePerformanceOutput BaselinePerformanceOutput,
    DriverRacecraftEvaluation RacecraftEvaluation,
    RacecraftEventResolutionOutput RacecraftResolutionOutput,
    DriverImmediateConsequenceOutput ImmediateConsequenceOutput,
    MentalStateTransitionOutput MentalStateTransitionOutput,
    IReadOnlyList<DriverSimulationStageTraceEntry> ExecutionTrace,
    MentalCadenceContext? MentalCadenceContext = null,
    LapMentalSummary? LapMentalSummary = null,
    SessionMentalSummary? SessionMentalSummary = null,
    WeekendMentalSummary? WeekendMentalSummary = null,
    RacecraftContinuityContext? RacecraftContinuityContext = null);
