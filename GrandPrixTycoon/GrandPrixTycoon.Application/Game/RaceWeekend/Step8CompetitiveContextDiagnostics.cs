using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

internal sealed record Step8ProjectionComponentBreakdown(
    double PaceContribution,
    double CarPaceContribution,
    double ConsistencyContribution,
    double ConfidenceContribution,
    double FormContribution,
    double SessionBiasContribution,
    double PressurePenalty,
    double IssuePenalty,
    double SetupConfidence,
    double SetupBurden,
    double WetReadiness,
    double IssueBurden,
    double RecoveryReadiness,
    double FinalScore);

internal sealed record Step8ProjectedEntrant(
    string EntrantKey,
    string DriverName,
    int ProjectedPosition,
    double ProjectionScore,
    Step8ProjectionComponentBreakdown Breakdown);

internal sealed record Step8ProjectedRival(
    string EntrantKey,
    string DriverName,
    int ProjectedPosition,
    double ProjectionScore,
    double ScoreDelta,
    double ThreatPressure,
    double OpportunityPressure);

internal sealed record Step8NearbyFieldContext(
    Step8ProjectedRival? PrimaryAttackRival,
    Step8ProjectedRival? PrimaryDefenseRival,
    IReadOnlyList<Step8ProjectedRival> FrontWindow,
    IReadOnlyList<Step8ProjectedRival> RearWindow,
    double FieldDensity,
    double PackCompression,
    double OpportunityPressure,
    double ThreatPressure,
    double TrafficCompression,
    double ComparativeBalance);

internal sealed record Step8SessionStartupContext(
    string EntrantKey,
    int ProjectedPosition,
    string? PrimaryAttackTargetKey,
    string? PrimaryDefenseTargetKey,
    IReadOnlyList<string> NearbyEntrantKeys,
    double GapToAttackWindowSeconds,
    double GapToDefenseWindowSeconds,
    double StartupBattleSeed,
    double StartupTrafficSeed,
    double StartupIssueSeed,
    double StartupOpportunityPressure,
    double StartupThreatPressure,
    double StartupPackCompression,
    Step8ProjectionComponentBreakdown ProjectionBreakdown,
    Step8NearbyFieldContext NearbyFieldContext,
    Step8SessionCarryoverSummary? CarryoverSummary);

internal sealed record Step8FieldSnapshot(
    SessionType SessionType,
    double FieldDensity,
    IReadOnlyList<Step8ProjectedEntrant> OrderedEntrants,
    IReadOnlyDictionary<string, int> ProjectedOrder,
    IReadOnlyDictionary<string, Step8SessionStartupContext> StartupContexts);

internal sealed record Step8OwnerWindowTrace(
    int MinisectorIndex,
    MinisectorPhase Phase,
    MinisectorSpeedClass SpeedClass,
    int ActorPosition,
    string? PrimaryAttackTargetKey,
    string? PrimaryDefenseTargetKey,
    IReadOnlyList<string> NearbyEntrantKeys,
    double GapToAttackWindowSeconds,
    double GapToDefenseWindowSeconds,
    double OpportunityPressure,
    double ThreatPressure,
    double PackCompression,
    double TrafficDensity,
    double IssuePressure,
    DriverEventTriggerType RequestedTriggerType,
    RacecraftContinuityContext ContinuityContext);

internal sealed record Step8SessionOwnerDiagnostics(
    string EntrantKey,
    Step8SessionStartupContext StartupContext,
    IReadOnlyList<Step8OwnerWindowTrace> Windows);

internal sealed record Step8EntrantSessionDiagnostics(
    string EntrantKey,
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    SessionType SessionType,
    SessionMentalSummary SessionSummary,
    IReadOnlyList<DriverMinisectorExecutionResult> Results);

internal sealed record Step8BridgeSessionDiagnostics(
    SessionType SessionType,
    Step8FieldSnapshot FieldSnapshot,
    IReadOnlyDictionary<string, Step8SessionOwnerDiagnostics> OwnerDiagnostics,
    IReadOnlyDictionary<string, Step8SessionCarryoverSummary> GeneratedCarryover,
    IReadOnlyDictionary<string, Step8EntrantSessionDiagnostics> EntrantDiagnostics);

internal sealed record Step8BridgeBuildArtifact(
    SimulationBridgeResult PublicResult,
    Step8BridgeSessionDiagnostics QualifyingDiagnostics,
    Step8BridgeSessionDiagnostics RaceDiagnostics);
