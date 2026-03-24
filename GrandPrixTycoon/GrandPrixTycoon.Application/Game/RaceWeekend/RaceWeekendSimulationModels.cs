using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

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

public sealed record DriverExternalContextRefs(
    TireCompoundDefinition TireCompoundDefinition,
    VehiclePerformanceState VehiclePerformanceState,
    SetupBalanceState SetupBalanceState,
    WeatherTrackState WeatherTrackState,
    SessionContext SessionContext,
    DriverDrivingIntentContext DrivingIntentContext);

public sealed record DriverSimulationFoundation(
    DriverModelRoot Driver,
    DriverBeliefEstimateState BeliefEstimateState,
    TireSetState TireState,
    DriverExternalContextRefs ExternalContextRefs)
{
    public DriverSimulationFoundation WithTireState(TireSetState tireState) =>
        this with { TireState = tireState };

    public DriverSimulationFoundation WithDriver(DriverModelRoot driver) =>
        this with { Driver = driver };

    public DriverSimulationFoundation WithBeliefState(DriverBeliefEstimateState beliefState) =>
        this with { BeliefEstimateState = beliefState };
}

public sealed record SimulationEntrant(
    long? DriverPageId,
    string DriverName,
    int? TeamId,
    string TeamName,
    int EntryId,
    CarSnapshot CarSnapshot,
    DriverSimulationFoundation DriverFoundation)
{
    public SimulationEntrant WithDriverFoundation(DriverSimulationFoundation driverFoundation) =>
        this with { DriverFoundation = driverFoundation };
}

public sealed record RaceWeekendSimulationContext(
    Guid GameId,
    RaceWeekendContext Weekend,
    string SeriesSlug,
    TrackDemandProfile TrackProfile,
    SeriesSimulationProfile SeriesProfile,
    IReadOnlyList<SimulationEntrant> Entrants,
    int BaseSeed,
    // Nullable default supports test construction and prevents hard failures on legacy bridge calls.
    // RaceWeekendSimulationContextFactory always resolves a non-null WeekendWeatherTruth in production.
    WeekendWeatherTruth? WeekendWeatherTruth = null);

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
