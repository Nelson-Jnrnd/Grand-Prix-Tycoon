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

public sealed record MentalStateTransitionOutput(
    DriverDynamicState UpdatedDynamicState,
    DriverRelationshipState UpdatedRelationshipState,
    MentalRuntimeInfluenceOutputs RuntimeInfluenceOutputs,
    CooperationAndObedienceOutputs CooperationAndObedienceOutputs,
    MentalTransitionSignalSet SignalSet);
