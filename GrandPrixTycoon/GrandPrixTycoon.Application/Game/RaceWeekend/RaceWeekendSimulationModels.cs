using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public enum MinisectorPhase
{
    Entry,
    Apex,
    Exit,
    Straight
}

public enum MinisectorSpeedClass
{
    Low,
    Medium,
    High
}

public sealed record MinisectorDefinition(
    MinisectorPhase Phase,
    MinisectorSpeedClass SpeedClass,
    double Weight);

public sealed record TrackDemandProfile(
    string ProfileName,
    IReadOnlyList<MinisectorDefinition> Minisectors);

public sealed record DriverPerformanceProfile(
    double BrakingCommitment,
    double CornerPrecision,
    double TractionApplication,
    double Consistency,
    double TirePreservation);

public sealed record SimulationEntrant(
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int EntryId,
    CarSnapshot CarSnapshot,
    DriverPerformanceProfile DriverProfile);

public sealed record RaceWeekendSimulationContext(
    Guid GameId,
    RaceWeekendContext Weekend,
    TrackDemandProfile TrackProfile,
    IReadOnlyList<SimulationEntrant> Entrants,
    int BaseSeed);

public sealed record MinisectorPerformanceProfile(
    double EntryLow,
    double EntryMedium,
    double EntryHigh,
    double ApexLow,
    double ApexMedium,
    double ApexHigh,
    double ExitLow,
    double ExitMedium,
    double ExitHigh,
    double StraightLow,
    double StraightMedium,
    double StraightHigh);

public sealed record EntrantSimulationProfile(
    SimulationEntrant Entrant,
    MinisectorPerformanceProfile MinisectorPerformance,
    double SetupExtraction,
    double Consistency,
    double TireRetention,
    double ReliabilityScore,
    double QualifyingBaseScore,
    double RaceBaseScore,
    double RetirementRisk);

public sealed record SimulationBridgeResult(
    TrackDemandProfile TrackProfile,
    IReadOnlyList<EntrantSimulationProfile> Entrants);
