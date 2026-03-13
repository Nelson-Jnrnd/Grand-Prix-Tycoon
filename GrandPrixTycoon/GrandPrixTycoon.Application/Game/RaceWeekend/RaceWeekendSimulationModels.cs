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

public sealed record MinisectorKey(
    MinisectorPhase Phase,
    MinisectorSpeedClass SpeedClass);

public sealed record MinisectorDefinition(
    MinisectorPhase Phase,
    MinisectorSpeedClass SpeedClass,
    double Weight,
    double TireStress,
    double ReliabilityStress,
    double EnergyRelevance);

public sealed record TrackDemandSummary(
    string Label,
    double Weight);

public sealed record TrackDemandProfile(
    string ProfileName,
    IReadOnlyList<MinisectorDefinition> Minisectors,
    IReadOnlyList<TrackDemandSummary> DemandSummaries);

public sealed record SeriesSimulationProfile(
    string SeriesSlug,
    bool IsSpecSeries,
    bool UsesEnergyDeployment,
    double HardwareDifferentiationFactor,
    double SetupInfluence,
    double TireInfluence,
    double ReliabilityInfluence,
    double SpecPerformanceCompression,
    double DeratingRiskScale,
    double FailureRiskScale);

public sealed record DriverBridgeInput(
    double EntryExecution,
    double ApexExecution,
    double ExitExecution,
    double StraightExecution,
    double Consistency,
    double TirePreservation);

public sealed record SetupBridgeInput(
    double GlobalExtraction,
    double Consistency,
    IReadOnlyDictionary<MinisectorKey, double>? MinisectorOffsets = null);

public sealed record TireBridgeInput(
    double RaceRetention,
    double DegradationResistance);

public sealed record ReliabilityBridgeInput(
    double ReliabilityBuffer,
    double DeratingResistance,
    double FailureResistance);

public sealed record SimulationEntrant(
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int EntryId,
    CarSnapshot CarSnapshot,
    DriverBridgeInput DriverInput,
    SetupBridgeInput SetupInput,
    TireBridgeInput TireInput,
    ReliabilityBridgeInput ReliabilityInput);

public sealed record RaceWeekendSimulationContext(
    Guid GameId,
    RaceWeekendContext Weekend,
    string SeriesSlug,
    TrackDemandProfile TrackProfile,
    SeriesSimulationProfile SeriesProfile,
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
    double StraightHigh)
{
    public double Resolve(MinisectorPhase phase, MinisectorSpeedClass speedClass) =>
        (phase, speedClass) switch
        {
            (MinisectorPhase.Entry, MinisectorSpeedClass.Low) => EntryLow,
            (MinisectorPhase.Entry, MinisectorSpeedClass.Medium) => EntryMedium,
            (MinisectorPhase.Entry, MinisectorSpeedClass.High) => EntryHigh,
            (MinisectorPhase.Apex, MinisectorSpeedClass.Low) => ApexLow,
            (MinisectorPhase.Apex, MinisectorSpeedClass.Medium) => ApexMedium,
            (MinisectorPhase.Apex, MinisectorSpeedClass.High) => ApexHigh,
            (MinisectorPhase.Exit, MinisectorSpeedClass.Low) => ExitLow,
            (MinisectorPhase.Exit, MinisectorSpeedClass.Medium) => ExitMedium,
            (MinisectorPhase.Exit, MinisectorSpeedClass.High) => ExitHigh,
            (MinisectorPhase.Straight, MinisectorSpeedClass.Low) => StraightLow,
            (MinisectorPhase.Straight, MinisectorSpeedClass.Medium) => StraightMedium,
            _ => StraightHigh
        };
}

public sealed record EntrantSessionPaceProfile(
    double QualifyingPace,
    double RacePace,
    double DegradationResistance,
    double DeratingExposure,
    double FailureExposure);

public sealed record EntrantModifierProfile(
    double SetupExtraction,
    double ConsistencyRetention,
    double RacePaceRetention,
    double ReliabilityBuffer);

public sealed record EntrantPerformanceExplanation(
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Weaknesses,
    IReadOnlyList<string> ModifierNotes);

public sealed record EntrantEventPerformanceProfile(
    SimulationEntrant Entrant,
    IReadOnlyDictionary<CarAttribute, int> BaseCarAttributes,
    MinisectorPerformanceProfile EffectivePerformance,
    EntrantModifierProfile Modifiers,
    EntrantSessionPaceProfile SessionPace,
    EntrantPerformanceExplanation Explanation);

public sealed record SimulationBridgeResult(
    string SeriesSlug,
    SeriesSimulationProfile SeriesProfile,
    TrackDemandProfile TrackProfile,
    IReadOnlyList<EntrantEventPerformanceProfile> Entrants);
