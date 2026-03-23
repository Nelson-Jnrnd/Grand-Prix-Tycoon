namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public sealed record RacecraftEventContext(
    RacecraftEventType EventType,
    RacecraftEventTriggerPoint TriggerPoint,
    DriverEventTriggerType DriverEventTriggerType,
    bool IsAuthorized,
    bool HasTrafficConstraint,
    bool HasIssueContext);

public sealed record RacecraftTimingConsequences(
    double TimeDeltaSeconds,
    double MomentumLossFactor);

public sealed record RacecraftPositionConsequences(
    int PositionDelta,
    bool PassCompleted,
    bool PositionMaintained,
    bool SideBySideContinues);

public sealed record RacecraftStabilityConsequences(
    double MistakeExposureSpike,
    double OffLinePenaltyFactor);

public sealed record RacecraftMentalHooks(
    double ConfidencePositiveSignal,
    double ConfidenceNegativeSignal,
    double PressureIncreaseSignal,
    double PressureReliefSignal,
    double MoraleShiftSignal);

public sealed record RacecraftEventResolutionOutput(
    RacecraftEventType EventType,
    RacecraftOutcomeState OutcomeState,
    RacecraftTimingConsequences TimingConsequences,
    RacecraftPositionConsequences PositionConsequences,
    RacecraftStabilityConsequences StabilityConsequences,
    RacecraftMentalHooks MentalHooks,
    double ActorAdvantageSignal,
    double OpponentAdvantageSignal,
    double EventIntensity,
    bool EventFailedCleanly,
    bool EventCausedMistakeExposureSpike,
    bool EventRequestsStateWriteBack);

