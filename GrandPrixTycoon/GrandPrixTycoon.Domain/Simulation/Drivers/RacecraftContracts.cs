namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public sealed record RaceOrderContext(
    int ActorPosition,
    int OpponentPosition,
    double GapToOpponentSeconds,
    double GapFrontSeconds,
    double GapBackSeconds,
    bool SameLapBattle,
    bool BlueFlagContext,
    bool SafetyCarOrRestartContext,
    bool DrsOrEquivalentAssistAvailable);

public sealed record LocalBattleContext(
    double RelativePaceDelta,
    double OverlapFraction,
    double ApproachDeltaSpeedKph,
    double DirtyAirSeverity,
    double SlipstreamAssistFactor,
    double LineCommitmentPressure,
    double OffLineRequirementSeverity,
    double CongestionSeverity,
    double OpponentAttackQuality,
    double OpponentDefenseQuality,
    double OpponentStabilityQuality,
    double OpponentIssuePressure,
    bool SideBySideState,
    bool BrakingZoneOpportunity,
    bool TractionZoneOpportunity,
    bool VisibilityCompromised);

public sealed record CarIssueManagementContext(
    bool ActiveIssueManagement,
    double IssueSeverity,
    double AllowedRiskBudgetFraction,
    double RequiredConservatismFraction,
    double PowerLimitationFraction,
    double BrakingLimitationFraction,
    double StabilityPenaltyFraction);

public sealed record RacecraftContinuityContext(
    bool ContestedOrderPersists,
    bool OngoingAttackWindow,
    bool OngoingDefenseWindow,
    bool SideBySideCarryover,
    double BattleIntensityCarryover,
    double TrafficPressureCarryover,
    double IssueManagementPressureCarryover,
    double OpponentLockStrength,
    int ConsecutiveBattleSamples,
    int ConsecutiveTrafficSamples);

public sealed record RacecraftEventContext(
    RacecraftEventType EventType,
    RacecraftEventTriggerPoint TriggerPoint,
    DriverEventTriggerType DriverEventTriggerType,
    bool IsAuthorized,
    RaceOrderContext RaceOrderContext,
    LocalBattleContext LocalBattleContext,
    CarIssueManagementContext ActorIssueManagementContext,
    CarIssueManagementContext OpponentIssueManagementContext,
    RacecraftContinuityContext ContinuityContext);

public sealed record RacecraftTimingConsequences(
    double TimeDeltaSeconds,
    double MomentumDeltaFactor,
    double SpacingDeltaSeconds);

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
    double MoraleShiftSignal,
    double RecoveryOpportunitySignal,
    double IssueBurdenSignal);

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
