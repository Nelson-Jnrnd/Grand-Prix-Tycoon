namespace GrandPrixTycoon.Domain.Simulation.Drivers;

public sealed record DriverIdentity(
    long? DriverPageId,
    string DisplayName,
    int? TeamId = null,
    string? TeamName = null);

public sealed record DriverPaceProfile(
    double EntryExecutionBaseline,
    double ApexExecutionBaseline,
    double ExitExecutionBaseline,
    double StraightExecutionBaseline);

public sealed record DriverExecutionDescriptorProfile(
    double ConsistencyBaseline,
    double AdaptationBaseline,
    double RecoveryBaseline);

public sealed record DriverMentalDescriptorProfile(
    double ComposureBaseline,
    double DisciplineBaseline,
    double CooperationBaseline,
    double PressureToleranceBaseline);

public sealed record DriverSensitivityProfile(
    double EntryBalanceSensitivity,
    double ApexBalanceSensitivity,
    double ExitBalanceSensitivity,
    double UndersteerComfortBias,
    double OversteerComfortBias,
    double TirePreservationTendency,
    double WetDiscomfortSensitivity);

public sealed record DriverProfileTruth(
    DriverPaceProfile PaceProfile,
    DriverExecutionDescriptorProfile ExecutionDescriptors,
    DriverMentalDescriptorProfile MentalDescriptors,
    DriverSensitivityProfile Sensitivities);

public sealed record ConfidenceState(
    double ConfidenceLevel,
    double ConfidenceTrend,
    double ConfidenceRecoveryBias,
    double RecentConfidenceShock);

public sealed record MoraleState(
    double MoraleLevel,
    double MoraleTrend,
    double TeamSatisfaction,
    double RoleSecurityFeeling);

public sealed record PressureState(
    double PressureLoad,
    double PressureSpike,
    double RecentErrorBurden);

public sealed record FormState(
    double FormLevel,
    double FormTrend);

public sealed record AvailabilityState(
    double FatigueLevel,
    double StressAccumulation);

public sealed record DriverDynamicState(
    ConfidenceState ConfidenceState,
    MoraleState MoraleState,
    PressureState PressureState,
    FormState FormState,
    AvailabilityState AvailabilityState);

public sealed record CarFamiliarityState(
    double CarFamiliarity,
    double PlatformFamiliarity,
    double CurrentVehicleConfidence);

public sealed record TeamFamiliarityState(
    double TeamFamiliarity,
    double EngineerCommunicationRhythm,
    double OperationalTrust);

public sealed record TrackFamiliarityState(
    int? TrackId,
    double TrackFamiliarity,
    double ReferenceConfidence);

public sealed record DriverFamiliarityState(
    CarFamiliarityState CarFamiliarityState,
    TeamFamiliarityState TeamFamiliarityState,
    TrackFamiliarityState TrackFamiliarityState);

public sealed record RelationshipTargetKey(
    string TargetId,
    RelationshipTargetRole TargetRole,
    string Channel);

public sealed record DirectionalRelationshipRecord(
    double Trust,
    double Respect,
    double CommunicationQuality,
    double ObedienceAlignment,
    double Resentment,
    double SupportFeeling,
    double Stability);

public sealed record DriverRelationshipState(
    IReadOnlyDictionary<RelationshipTargetKey, DirectionalRelationshipRecord> Relationships);

public sealed record DriverBeliefEstimateState(
    double EstimatedEntryExecution,
    double EstimatedApexExecution,
    double EstimatedExitExecution,
    double EstimatedStraightExecution,
    double EstimatedConsistency,
    double EstimatedBalanceSensitivity,
    double EstimatedConfidenceRead,
    double EstimateConfidence);

public sealed record DriverModelRoot(
    DriverIdentity Identity,
    DriverProfileTruth ProfileTruth,
    DriverDynamicState DynamicState,
    DriverFamiliarityState FamiliarityState,
    DriverRelationshipState RelationshipState);

public sealed record MinisectorKey(
    MinisectorPhase Phase,
    MinisectorSpeedClass SpeedClass);

public sealed record VehiclePerformanceState(
    double ReliabilityBuffer,
    double DeratingResistance,
    double FailureResistance,
    bool HasActiveIssue = false,
    double IssueSeverity = 0d);

public sealed record SetupBalanceState(
    double GlobalExtraction,
    double Consistency,
    double EntryBalanceMismatch,
    double ApexBalanceMismatch,
    double ExitBalanceMismatch,
    IReadOnlyDictionary<MinisectorKey, double>? MinisectorOffsets = null);

public sealed record WeatherTrackState(
    double AmbientTempC,
    double TrackTempC,
    double TrackRubberFraction,
    double SurfaceWetnessFraction,
    double StandingWaterFraction,
    double VisibilityFraction,
    SurfaceStateClass SurfaceStateClass);

public sealed record SessionContext(
    SessionDrivingMode DrivingMode,
    string SessionName,
    int? TrackId,
    string? TrackName);

public sealed record LapContext(
    int LapNumber,
    bool IsStartLap = false,
    bool IsRestartLap = false,
    double FuelMassKg = 0d,
    double TrafficDensity = 0d);

public sealed record MinisectorContext(
    MinisectorPhase Phase,
    MinisectorSpeedClass SpeedClass,
    double MinisectorLengthMeters,
    double NominalDeltaTimeSeconds,
    int SequenceIndex,
    DriverEventTriggerType EventTriggerType = DriverEventTriggerType.None);

public sealed record DriverDrivingIntentContext(
    double AttackIntent,
    double PreservationIntent,
    double RiskLevel,
    double IssueManagementConservatism);

public sealed record DriverDerivationInput(
    DriverProfileTruth ProfileTruth,
    DriverDynamicState DynamicState,
    DriverFamiliarityState FamiliarityState,
    DriverRelationshipState RelationshipState,
    VehiclePerformanceState VehiclePerformanceState,
    SetupBalanceState SetupBalanceState,
    TireSetState TireSetState,
    TireCompoundDefinition TireCompoundDefinition,
    WeatherTrackState WeatherTrackState,
    SessionContext SessionContext,
    LapContext LapContext,
    MinisectorContext MinisectorContext,
    DriverDrivingIntentContext DrivingIntentContext);

