namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public sealed record MentalRuntimeInfluenceOutputs(
    double DeliveryRealizationFactor,
    double AdaptationTrustFactor,
    double MistakeEscalationModifier,
    double RiskCompressionFactor,
    double PressureExecutionModifier,
    double RecoveryMomentumFactor);

public sealed record CooperationAndObedienceOutputs(
    double CooperationQuality,
    double ObedienceQuality,
    double CommunicationQuality);

public sealed record CompetitivePressureContext(
    double ChampionshipStakesSignal,
    double PositionThreatSignal,
    double StartOrRestartIntensitySignal,
    double WetUncertaintyCarrySignal,
    double IssueSeveritySignal,
    double TrafficCompressionSignal);

public sealed record MentalCadenceContext(
    MentalCadenceBoundary Boundary,
    int SessionSequence,
    int LapNumber,
    int MinisectorIndex,
    bool IsFinalMinisectorOfLap,
    bool IsSessionBoundary,
    bool IsWeekendBoundary);

public sealed record MentalPerformanceSummary(
    double ExecutionCleanlinessSignal,
    double ExecutionErrorLoad,
    double MajorMistakeShockSignal,
    double AdaptationSuccessSignal,
    double RhythmStabilitySignal,
    double ResultVsExpectationSignal,
    double IssueManagementBurdenSignal);

public sealed record MentalTransitionSignalSet(
    double ConfidencePositiveSignal,
    double ConfidenceNegativeSignal,
    double MoralePositiveSignal,
    double MoraleNegativeSignal,
    double PressureIncreaseSignal,
    double PressureReliefSignal,
    double RecoveryOpportunitySignal,
    double CooperationStrainSignal,
    double CooperationSupportSignal);

public sealed record MentalAggregateInputs(
    MentalTransitionSignalSet SignalTotals,
    MentalPerformanceSummary PerformanceTotals,
    double AcuteShockLoad,
    double RoutineTrendLoad,
    int MinisectorSamples,
    int EventCount,
    int BattleSamples,
    int TrafficSamples,
    int IssueSamples);

public sealed record LapMentalSummary(
    int LapNumber,
    MentalAggregateInputs AggregateInputs);

public sealed record SessionMentalSummary(
    string SessionName,
    SessionDrivingMode DrivingMode,
    int LapCount,
    MentalAggregateInputs AggregateInputs);

public sealed record WeekendMentalSummary(
    int SessionCount,
    MentalAggregateInputs AggregateInputs);

public sealed record MentalCommitTrace(
    MentalCadenceContext CadenceContext,
    bool AppliedImmediateCommit,
    bool AppliedBoundaryCommit,
    LapMentalSummary? LapSummary,
    SessionMentalSummary? SessionSummary,
    WeekendMentalSummary? WeekendSummary);

public sealed record MentalStateTransitionInput(
    MentalTransitionTriggerType TriggerType,
    MentalCadenceContext CadenceContext,
    DriverProfileTruth ProfileTruth,
    DriverDynamicState DynamicState,
    DriverFamiliarityState FamiliarityState,
    DriverRelationshipState RelationshipState,
    DriverDerivedOutputs BaseDriverOutputs,
    WetMentalHooks WetMentalHooks,
    RacecraftMentalHooks RacecraftMentalHooks,
    MentalPerformanceSummary PerformanceSummary,
    CompetitivePressureContext CompetitivePressureContext,
    LapMentalSummary? LapSummary,
    SessionMentalSummary? SessionSummary,
    WeekendMentalSummary? WeekendSummary);

public sealed record MentalStateTransitionOutput(
    DriverDynamicState UpdatedDynamicState,
    DriverRelationshipState UpdatedRelationshipState,
    MentalRuntimeInfluenceOutputs RuntimeInfluenceOutputs,
    CooperationAndObedienceOutputs CooperationAndObedienceOutputs,
    MentalTransitionSignalSet SignalSet,
    MentalCommitTrace CommitTrace);
